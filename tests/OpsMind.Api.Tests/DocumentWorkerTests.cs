using System.Collections.Concurrent;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using OpsMind.Modules.Documents;
using OpsMind.Modules.Documents.Parsing;
using static OpsMind.Api.Tests.DocumentRequests;

namespace OpsMind.Api.Tests;

// The queue of the worker. Parsers that hang or crash are stand-ins for hostile files.
[Collection(PostgresCollection.Name)]
public sealed class DocumentWorkerTests(PostgresFixture postgres)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Parallel_workers_never_take_the_same_document()
    {
        await using var api = await postgres.StartApiAsync();
        var cookie = await SignInAsync(api);
        await postgres.ProcessDocumentsAsync();
        var texts = Enumerable.Range(1, 20).Select(number => $"document {number}").ToList();
        foreach (var text in texts)
        {
            await api.AddDocumentAsync(cookie, "a.txt", Encoding.UTF8.GetBytes(text));
        }

        var parsed = new ConcurrentBag<string>();
        await using var services = WorkerWith((kind, content, cancellation) =>
        {
            parsed.Add(Encoding.UTF8.GetString(content));
            Thread.Sleep(20);
            return DocumentParser.Parse(kind, content, cancellation);
        });
        var finished = await Task.WhenAll(Enumerable.Range(1, 4).Select(_ => WorkAsync(services)));

        Assert.All(finished, Assert.True);
        Assert.Equal(texts.Order(StringComparer.Ordinal), parsed.Order(StringComparer.Ordinal));
        Assert.All((await api.GetJsonAsync(Documents, cookie)).EnumerateArray(), document => Assert.Equal("Ready", document.GetProperty("status").GetString()));
    }

    [Fact]
    public async Task Document_of_a_dead_worker_is_taken_over_when_its_claim_expires()
    {
        await using var api = await postgres.StartApiAsync();
        var cookie = await SignInAsync(api);
        await postgres.ProcessDocumentsAsync();
        var id = await api.AddDocumentAsync(cookie, "a.txt", "the text"u8.ToArray());

        await CrashAsync();
        await postgres.ProcessDocumentsAsync();
        Assert.Equal("Processing", await api.StateOfAsync(cookie, id));

        await ExpireClaimAsync(id);
        await postgres.ProcessDocumentsAsync();
        Assert.Equal("Ready", await api.StateOfAsync(cookie, id));
        Assert.Equal(["the text"], await api.TextsOfAsync(cookie, id));
    }

    [Fact]
    public async Task Document_that_kills_three_workers_is_given_up()
    {
        await using var api = await postgres.StartApiAsync();
        var cookie = await SignInAsync(api);
        await postgres.ProcessDocumentsAsync();
        var id = await api.AddDocumentAsync(cookie, "a.txt", "deadly"u8.ToArray());

        for (var attempt = 1; attempt <= 3; attempt++)
        {
            await CrashAsync();
            Assert.Equal("Processing", await api.StateOfAsync(cookie, id));
            await ExpireClaimAsync(id);
        }

        await postgres.ProcessDocumentsAsync();
        Assert.Equal("Failed Crashed", await api.StateOfAsync(cookie, id));
    }

    [Fact]
    public async Task Parser_that_hangs_ends_the_work()
    {
        await using var api = await postgres.StartApiAsync();
        var cookie = await SignInAsync(api);
        await postgres.ProcessDocumentsAsync();
        var id = await api.AddDocumentAsync(cookie, "a.txt", "endless"u8.ToArray());
        var next = await api.AddDocumentAsync(cookie, "b.txt", "next"u8.ToArray());

        using var release = new ManualResetEventSlim();
        await using var services = WorkerWith(
            (_, _, _) =>
            {
                release.Wait(Cancellation);
                throw new InvalidOperationException();
            },
            TimeSpan.FromMilliseconds(200));
        var finished = await WorkAsync(services);
        release.Set();

        Assert.False(finished);
        Assert.Equal("Failed TimedOut", await api.StateOfAsync(cookie, id));
        Assert.Equal("Pending", await api.StateOfAsync(cookie, next));
    }

    [Fact]
    public async Task Stopped_worker_gives_its_document_back_without_counting_the_attempt()
    {
        await using var api = await postgres.StartApiAsync();
        var cookie = await SignInAsync(api);
        await postgres.ProcessDocumentsAsync();
        var id = await api.AddDocumentAsync(cookie, "a.txt", "interrupted"u8.ToArray());

        for (var stop = 1; stop <= 4; stop++)
        {
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
            await using var services = WorkerWith((_, _, stopped) =>
            {
                cancellation.Cancel();
                stopped.WaitHandle.WaitOne();
                throw new OperationCanceledException(stopped);
            });

            Assert.True(await DocumentsModule.ProcessAsync(services, once: false, Guid.NewGuid(), _ => { }, cancellation.Token));
            Assert.Equal("Pending", await api.StateOfAsync(cookie, id));
        }

        await postgres.ProcessDocumentsAsync();
        Assert.Equal("Ready", await api.StateOfAsync(cookie, id));
    }

    [Fact]
    public async Task Document_deleted_during_processing_stays_deleted()
    {
        await using var api = await postgres.StartApiAsync();
        var cookie = await SignInAsync(api);
        await postgres.ProcessDocumentsAsync();
        var id = await api.AddDocumentAsync(cookie, "a.txt", "gone"u8.ToArray());

        await using var services = WorkerWith((kind, content, cancellation) =>
        {
            Assert.Equal(1, Wait(postgres.ExecuteAsync("""DELETE FROM documents."Documents" WHERE "Id" = $1""", id)));
            return DocumentParser.Parse(kind, content, cancellation);
        });

        Assert.True(await WorkAsync(services));
        Assert.Empty((await api.GetJsonAsync(Documents, cookie)).EnumerateArray());
    }

    [Fact]
    public async Task Late_result_of_a_worker_taken_for_dead_is_dropped()
    {
        await using var api = await postgres.StartApiAsync();
        var cookie = await SignInAsync(api);
        await postgres.ProcessDocumentsAsync();
        var id = await api.AddDocumentAsync(cookie, "a.txt", "right"u8.ToArray());

        await using var services = WorkerWith((kind, _, cancellation) =>
        {
            Wait(ExpireClaimAsync(id));
            postgres.ProcessDocumentsAsync().GetAwaiter().GetResult();
            return DocumentParser.Parse(kind, "late"u8.ToArray(), cancellation);
        });

        Assert.True(await WorkAsync(services));
        Assert.Equal(["right"], await api.TextsOfAsync(cookie, id));
    }

    // The status alone would not stop it here: the document is being processed, but by somebody else.
    [Fact]
    public async Task Late_result_is_dropped_while_another_worker_is_busy()
    {
        await using var api = await postgres.StartApiAsync();
        var cookie = await SignInAsync(api);
        await postgres.ProcessDocumentsAsync();
        var id = await api.AddDocumentAsync(cookie, "a.txt", "right"u8.ToArray());
        using var secondHasClaimed = new ManualResetEventSlim();
        using var firstIsDone = new ManualResetEventSlim();

        await using var second = WorkerWith((kind, content, cancellation) =>
        {
            secondHasClaimed.Set();
            firstIsDone.Wait(cancellation);
            return DocumentParser.Parse(kind, content, cancellation);
        });
        Task<bool>? secondWork = null;
        await using var first = WorkerWith((kind, _, cancellation) =>
        {
            Wait(ExpireClaimAsync(id));
            secondWork = WorkAsync(second);
            secondHasClaimed.Wait(cancellation);
            return DocumentParser.Parse(kind, "late"u8.ToArray(), cancellation);
        });

        await using (var scope = first.CreateAsyncScope())
        {
            Assert.Equal(WorkResult.Processed, await scope.ServiceProvider.GetRequiredService<DocumentWorker>().ProcessNextAsync(Guid.NewGuid(), _ => { }, Cancellation));
        }

        Assert.Equal("Processing", await api.StateOfAsync(cookie, id));
        Assert.Empty(await api.TextsOfAsync(cookie, id));
        firstIsDone.Set();
        Assert.True(await secondWork!);
        Assert.Equal(["right"], await api.TextsOfAsync(cookie, id));
    }

    [Fact]
    public async Task Tenants_take_turns()
    {
        await using var api = await postgres.StartApiAsync();
        await postgres.ProcessDocumentsAsync();
        var many = await SignInAsync(api);
        var few = await SignInAsync(api);
        foreach (var (cookie, text) in new[] { (many, "many 1"), (many, "many 2"), (many, "many 3"), (many, "many 4"), (few, "few 1"), (few, "few 2") })
        {
            await api.AddDocumentAsync(cookie, "a.txt", Encoding.UTF8.GetBytes(text));
        }

        var order = new List<string>();
        await using var services = WorkerWith((kind, content, cancellation) =>
        {
            order.Add(Encoding.UTF8.GetString(content));
            return DocumentParser.Parse(kind, content, cancellation);
        });
        await WorkAsync(services);
        Assert.Equal(["many 1", "few 1", "many 2", "few 2", "many 3", "many 4"], order);

        // Deleting everything does not bring the tenant back to the front.
        order.Clear();
        foreach (var document in (await api.GetJsonAsync(Documents, many)).EnumerateArray())
        {
            using var deleted = await api.SendAsync(HttpMethod.Delete, $"{Documents}/{document.GetProperty("id")}", many);
        }

        await api.AddDocumentAsync(many, "a.txt", "many 5"u8.ToArray());
        await api.AddDocumentAsync(few, "a.txt", "few 3"u8.ToArray());
        await WorkAsync(services);
        Assert.Equal(["few 3", "many 5"], order);
    }

    [Fact]
    public async Task Next_worker_of_the_same_supervisor_takes_over_at_once()
    {
        await using var api = await postgres.StartApiAsync();
        var cookie = await SignInAsync(api);
        await postgres.ProcessDocumentsAsync();
        var id = await api.AddDocumentAsync(cookie, "a.txt", "deadly"u8.ToArray());
        var worker = Guid.NewGuid();

        for (var attempt = 1; attempt <= 3; attempt++)
        {
            await CrashAsync(worker);
            Assert.Equal("Processing", await api.StateOfAsync(cookie, id));
        }

        await using var services = WorkerWith(DocumentParser.Parse);
        Assert.True(await DocumentsModule.ProcessAsync(services, once: true, worker, _ => { }, Cancellation));
        Assert.Equal("Failed Crashed", await api.StateOfAsync(cookie, id));
    }

    [Fact]
    public async Task Processing_again_replaces_the_text()
    {
        await using var api = await postgres.StartApiAsync();
        var cookie = await SignInAsync(api);
        var id = await api.AddDocumentAsync(cookie, "a.md", "# one\n# two"u8.ToArray());
        await postgres.ProcessDocumentsAsync();
        Assert.Equal(["# one", "# two"], await api.TextsOfAsync(cookie, id));

        await QueueAgainAsync();
        await postgres.ProcessDocumentsAsync();
        Assert.Equal(["# one", "# two"], await api.TextsOfAsync(cookie, id));

        await QueueAgainAsync();
        await using var services = WorkerWith((_, _, _) => throw new ParsingException(DocumentFailure.Unreadable));
        await WorkAsync(services);
        Assert.Equal("Failed Unreadable", await api.StateOfAsync(cookie, id));
        Assert.Empty(await api.TextsOfAsync(cookie, id));
        Assert.Equal(0, (await api.GetDocumentAsync(cookie, id)).GetProperty("sections").GetInt32());

        Task<int> QueueAgainAsync() => postgres.ExecuteAsync("""UPDATE documents."Documents" SET "Status" = 'Pending' WHERE "Id" = $1""", id);
    }

    private static T Wait<T>(Task<T> task) => task.GetAwaiter().GetResult();

    private async Task<string> SignInAsync(RunningApi api) => await api.SignInAsync(await postgres.CreateUserAsync(await postgres.CreateTenantAsync()));

    private static Task<bool> WorkAsync(IServiceProvider services) => DocumentsModule.ProcessAsync(services, once: true, Guid.NewGuid(), _ => { }, Cancellation);

    // An exhausted memory is the one exception that ends the process instead of failing the document.
    private async Task CrashAsync(Guid? worker = null)
    {
        await using var services = WorkerWith((_, _, _) => throw new InsufficientMemoryException());
        await Assert.ThrowsAsync<InsufficientMemoryException>(() => DocumentsModule.ProcessAsync(services, once: true, worker ?? Guid.NewGuid(), _ => { }, Cancellation));
    }

    private Task<int> ExpireClaimAsync(Guid id) =>
        postgres.ExecuteAsync("""UPDATE documents."Documents" SET "ClaimedAtUtc" = "ClaimedAtUtc" - interval '3 minutes' WHERE "Id" = $1""", id);

    private ServiceProvider WorkerWith(Func<DocumentKind, byte[], CancellationToken, ParsedDocument> parse, TimeSpan? limit = null) =>
        new ServiceCollection()
            .AddDocumentsModule(postgres.ConnectionString)
            .AddScoped(services => new DocumentWorker(services.GetRequiredService<DocumentsDbContext>()) { Parse = parse, ParseLimit = limit ?? TimeSpan.FromMinutes(1) })
            .BuildServiceProvider();
}

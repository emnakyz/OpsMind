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
        await EmptyQueueAsync();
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
        var finished = await Task.WhenAll(Enumerable.Range(1, 4).Select(_ => DocumentsModule.ProcessAsync(services, once: true, Cancellation)));

        Assert.All(finished, Assert.True);
        Assert.Equal(texts.Order(StringComparer.Ordinal), parsed.Order(StringComparer.Ordinal));
        Assert.All((await api.GetJsonAsync(Documents, cookie)).EnumerateArray(), document => Assert.Equal("Ready", document.GetProperty("status").GetString()));
    }

    [Fact]
    public async Task Document_of_a_dead_worker_is_taken_over_when_its_claim_expires()
    {
        await using var api = await postgres.StartApiAsync();
        var cookie = await SignInAsync(api);
        await EmptyQueueAsync();
        var id = await api.AddDocumentAsync(cookie, "a.txt", "the text"u8.ToArray());

        await CrashAsync();
        await EmptyQueueAsync();
        Assert.Equal("Processing", await api.StateOfAsync(cookie, id));

        await ExpireClaimAsync(id);
        await EmptyQueueAsync();
        Assert.Equal("Ready", await api.StateOfAsync(cookie, id));
        Assert.Equal(["the text"], await api.TextsOfAsync(cookie, id));
    }

    [Fact]
    public async Task Document_that_kills_three_workers_is_given_up()
    {
        await using var api = await postgres.StartApiAsync();
        var cookie = await SignInAsync(api);
        await EmptyQueueAsync();
        var id = await api.AddDocumentAsync(cookie, "a.txt", "deadly"u8.ToArray());

        for (var attempt = 1; attempt <= 3; attempt++)
        {
            await CrashAsync();
            Assert.Equal("Processing", await api.StateOfAsync(cookie, id));
            await ExpireClaimAsync(id);
        }

        await EmptyQueueAsync();
        Assert.Equal("Failed Crashed", await api.StateOfAsync(cookie, id));
    }

    [Fact]
    public async Task Parser_that_hangs_ends_the_work()
    {
        await using var api = await postgres.StartApiAsync();
        var cookie = await SignInAsync(api);
        await EmptyQueueAsync();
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
        var finished = await DocumentsModule.ProcessAsync(services, once: true, Cancellation);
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
        await EmptyQueueAsync();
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

            Assert.True(await DocumentsModule.ProcessAsync(services, once: false, cancellation.Token));
            Assert.Equal("Pending", await api.StateOfAsync(cookie, id));
        }

        await EmptyQueueAsync();
        Assert.Equal("Ready", await api.StateOfAsync(cookie, id));
    }

    [Fact]
    public async Task Document_deleted_during_processing_stays_deleted()
    {
        await using var api = await postgres.StartApiAsync();
        var cookie = await SignInAsync(api);
        await EmptyQueueAsync();
        var id = await api.AddDocumentAsync(cookie, "a.txt", "gone"u8.ToArray());

        await using var services = WorkerWith((kind, content, cancellation) =>
        {
            Assert.Equal(1, Wait(postgres.ExecuteAsync("""DELETE FROM documents."Documents" WHERE "Id" = $1""", id)));
            return DocumentParser.Parse(kind, content, cancellation);
        });

        Assert.True(await DocumentsModule.ProcessAsync(services, once: true, Cancellation));
        Assert.Empty((await api.GetJsonAsync(Documents, cookie)).EnumerateArray());
    }

    [Fact]
    public async Task Late_result_of_a_worker_taken_for_dead_is_dropped()
    {
        await using var api = await postgres.StartApiAsync();
        var cookie = await SignInAsync(api);
        await EmptyQueueAsync();
        var id = await api.AddDocumentAsync(cookie, "a.txt", "right"u8.ToArray());

        await using var services = WorkerWith((kind, _, cancellation) =>
        {
            Wait(ExpireClaimAsync(id));
            Wait(EmptyQueueAsync());
            return DocumentParser.Parse(kind, "late"u8.ToArray(), cancellation);
        });

        Assert.True(await DocumentsModule.ProcessAsync(services, once: true, Cancellation));
        Assert.Equal(["right"], await api.TextsOfAsync(cookie, id));
    }

    [Fact]
    public async Task Processing_again_replaces_the_text()
    {
        await using var api = await postgres.StartApiAsync();
        var cookie = await SignInAsync(api);
        var id = await api.AddDocumentAsync(cookie, "a.md", "# one\n# two"u8.ToArray());
        await EmptyQueueAsync();
        Assert.Equal(["# one", "# two"], await api.TextsOfAsync(cookie, id));

        await QueueAgainAsync();
        await EmptyQueueAsync();
        Assert.Equal(["# one", "# two"], await api.TextsOfAsync(cookie, id));

        await QueueAgainAsync();
        await using var services = WorkerWith((_, _, _) => throw new ParsingException(DocumentFailure.Unreadable));
        await DocumentsModule.ProcessAsync(services, once: true, Cancellation);
        Assert.Equal("Failed Unreadable", await api.StateOfAsync(cookie, id));
        Assert.Empty(await api.TextsOfAsync(cookie, id));
        Assert.Equal(0, (await api.GetDocumentAsync(cookie, id)).GetProperty("sections").GetInt32());

        Task<int> QueueAgainAsync() => postgres.ExecuteAsync("""UPDATE documents."Documents" SET "Status" = 'Pending' WHERE "Id" = $1""", id);
    }

    [Fact]
    public async Task Command_waits_for_documents_until_it_is_stopped()
    {
        await using var api = await postgres.StartApiAsync();
        var cookie = await SignInAsync(api);
        await EmptyQueueAsync();
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        using var error = new StringWriter();

        var command = OperatorCommands.RunAsync(
            ["process-documents", "--ConnectionStrings:OpsMind", postgres.ConnectionString], () => null, TextWriter.Null, error, stop.Token);
        await Task.Delay(500, Cancellation);
        var id = await api.AddDocumentAsync(cookie, "a.txt", "arrived later"u8.ToArray());
        for (var wait = 0; wait < 100 && await api.StateOfAsync(cookie, id) != "Ready"; wait++)
        {
            await Task.Delay(100, Cancellation);
        }

        Assert.Equal("Ready", await api.StateOfAsync(cookie, id));
        Assert.False(command.IsCompleted);
        await stop.CancelAsync();
        Assert.Equal((0, ""), (await command, error.ToString()));
    }

    private static T Wait<T>(Task<T> task) => task.GetAwaiter().GetResult();

    private async Task<string> SignInAsync(RunningApi api) => await api.SignInAsync(await postgres.CreateUserAsync(await postgres.CreateTenantAsync()));

    /// <summary>A working worker. Also clears what other tests left, because all tenants share the queue.</summary>
    private async Task<int> EmptyQueueAsync()
    {
        await PostgresFixture.RunAsync(postgres.ConnectionString, "process-documents", "--once");
        return 0;
    }

    // An exhausted memory is the one exception that ends the process instead of failing the document.
    private async Task CrashAsync()
    {
        await using var services = WorkerWith((_, _, _) => throw new InsufficientMemoryException());
        await Assert.ThrowsAsync<InsufficientMemoryException>(() => DocumentsModule.ProcessAsync(services, once: true, Cancellation));
    }

    private Task<int> ExpireClaimAsync(Guid id) =>
        postgres.ExecuteAsync("""UPDATE documents."Documents" SET "ClaimedAtUtc" = "ClaimedAtUtc" - interval '3 minutes' WHERE "Id" = $1""", id);

    private ServiceProvider WorkerWith(Func<DocumentKind, byte[], CancellationToken, ParsedDocument> parse, TimeSpan? limit = null) =>
        new ServiceCollection()
            .AddDocumentsModule(postgres.ConnectionString)
            .AddScoped(services => new DocumentWorker(services.GetRequiredService<DocumentsDbContext>()) { Parse = parse, ParseLimit = limit ?? TimeSpan.FromMinutes(1) })
            .BuildServiceProvider();
}

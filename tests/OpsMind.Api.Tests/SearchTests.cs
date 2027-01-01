using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using OpsMind.BuildingBlocks;
using OpsMind.Modules.Documents;
using OpsMind.Modules.Documents.Tests;
using static OpsMind.Api.Tests.DocumentRequests;

namespace OpsMind.Api.Tests;

[Collection(PostgresCollection.Name)]
public sealed class SearchTests(PostgresFixture postgres)
{
    private const string Search = "/api/v1/search";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Place_is_found_by_words_by_meaning_and_by_both()
    {
        await using var model = await FakeModel.StartAsync();
        model.Meanings["My account is locked"] = [1];
        model.Meanings["Beş hatalı denemeden"] = [0.9f, 0.4f];
        model.Meanings["waits 15 minutes"] = [8, 6]; // Of another length, which must not matter.
        await using var api = await postgres.StartApiAsync(model.EmbeddingSettings());
        var cookie = await SignInToNewTenantAsync(api);
        var turkish = await AddAsync(api, cookie, "vpn.md", "# VPN\n\n## Hesap kilitlendi\nBeş hatalı denemeden sonra 15 dakika beklenir.");
        var english = await AddAsync(api, cookie, "lock.txt", "A locked user waits 15 minutes.");
        var words = await AddAsync(api, cookie, "bank.txt", "The account of the bank was closed.");
        await AddAsync(api, cookie, "other.txt", "The printer is on the second floor.");
        await WorkAsync(model);

        var result = await SearchAsync(api, cookie, " My account is locked ");

        // lock.txt is second by meaning and first or second by words, so it wins. The other two are first or second in one list only.
        Assert.Equal(
            [
                $$"""{"documentId":"{{english}}","documentName":"lock.txt","place":{"fromLine":1,"toLine":1},"text":"A locked user waits 15 minutes.","matchedBy":["Words","Meaning"]}""",
                $$"""{"documentId":"{{turkish}}","documentName":"vpn.md","place":{"heading":"Hesap kilitlendi"},"text":"## Hesap kilitlendi\nBeş hatalı denemeden sonra 15 dakika beklenir.","matchedBy":["Meaning"]}""",
                $$"""{"documentId":"{{words}}","documentName":"bank.txt","place":{"fromLine":1,"toLine":1},"text":"The account of the bank was closed.","matchedBy":["Words"]}""",
            ],
            result.GetProperty("results").EnumerateArray().Select(hit => JsonSerializer.Serialize(hit, _readable)));
        Assert.Equal(["meaningSearched", "results"], result.EnumerateObject().Select(property => property.Name));
        Assert.True(result.GetProperty("meaningSearched").GetBoolean());

        // The title alone is no place to send a reader to. The embedded text names the document.
        Assert.Contains("vpn.md\n## Hesap kilitlendi\nBeş hatalı denemeden sonra 15 dakika beklenir.", model.Embedded.SelectMany(texts => texts));
        Assert.DoesNotContain("vpn.md\n# VPN", model.Embedded.SelectMany(texts => texts));
    }

    [Fact]
    public async Task Meaning_needs_a_similarity_of_at_least_the_threshold()
    {
        await using var model = await FakeModel.StartAsync();
        model.Meanings["question"] = [1];
        model.Meanings["near"] = [0.46f, MathF.Sqrt(1 - (0.46f * 0.46f))];
        model.Meanings["far"] = [0.44f, MathF.Sqrt(1 - (0.44f * 0.44f))];
        model.Meanings["opposite"] = [-1];
        await using var api = await postgres.StartApiAsync(model.EmbeddingSettings());
        var cookie = await SignInToNewTenantAsync(api);
        foreach (var text in new[] { "near", "far", "opposite" })
        {
            await AddAsync(api, cookie, $"{text}.txt", text);
        }

        await WorkAsync(model);

        Assert.Equal(["near.txt Meaning"], HitsOf(await SearchAsync(api, cookie, "question")));
    }

    [Fact]
    public async Task Both_rankings_are_merged()
    {
        await using var model = await FakeModel.StartAsync();
        model.Meanings["alpha beta gamma?"] = [1];
        model.Meanings["only meaning"] = [1, 0.1f];
        model.Meanings["second in both"] = [1, 0.5f];
        model.Meanings["third by meaning"] = [1, 0.9f];
        await using var api = await postgres.StartApiAsync(model.EmbeddingSettings());
        var cookie = await SignInToNewTenantAsync(api);
        await AddAsync(api, cookie, "words.txt", "alpha beta gamma");
        await AddAsync(api, cookie, "both.txt", "alpha beta, second in both");
        await AddAsync(api, cookie, "weak.txt", "alpha, third by meaning");
        await AddAsync(api, cookie, "meaning.txt", "only meaning");
        await WorkAsync(model);

        // 1/62 + 1/62, 1/63 + 1/63, and then twice 1/61, where meaning goes first.
        Assert.Equal(
            ["both.txt Words+Meaning", "weak.txt Words+Meaning", "meaning.txt Meaning", "words.txt Words"],
            HitsOf(await SearchAsync(api, cookie, "alpha beta gamma?")));
    }

    [Fact]
    public async Task One_document_gives_three_places_and_all_together_ten()
    {
        await using var api = await postgres.StartApiAsync();
        var cookie = await SignInToNewTenantAsync(api);
        await AddAsync(api, cookie, "long.md", string.Join("\n", Enumerable.Range(1, 60).Select(number => $"# Part {number}\nbackup backup backup")));
        for (var number = 1; number <= 9; number++)
        {
            await AddAsync(api, cookie, $"short {number}.txt", $"The backup number {number}");
        }

        await postgres.ProcessDocumentsAsync();
        var hits = HitsOf(await SearchAsync(api, cookie, "backup"));

        Assert.Equal(10, hits.Count);
        Assert.Equal(["long.md Words", "long.md Words", "long.md Words"], hits.Take(3));
        Assert.Equal(7, hits.Skip(3).Distinct().Count(hit => hit.StartsWith("short", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Every_type_has_its_place()
    {
        await using var api = await postgres.StartApiAsync();
        var cookie = await SignInToNewTenantAsync(api);
        using var pdf = await api.UploadAsync(cookie, "a.pdf", SampleFiles.Pdf("first", "the needle"));
        using var docx = await api.UploadAsync(cookie, "b.docx", SampleFiles.Docx(SampleFiles.Paragraph("Title", "Balk1") + SampleFiles.Paragraph("a needle", "Normal")));
        await AddAsync(api, cookie, "c.log", string.Concat(Enumerable.Repeat("x\n", 50)) + "needle\n");
        var longSection = $"# Long\n\n{new string('a', 1_100)}\n\nneedle {new string('b', 200)}";
        await AddAsync(api, cookie, "d.md", longSection);
        await postgres.ProcessDocumentsAsync();

        var results = (await SearchAsync(api, cookie, "needle")).GetProperty("results").EnumerateArray().ToList();

        Assert.Equal(
            ["""a.pdf {"page":2}""", """b.docx {"heading":"Title"}""", """c.log {"fromLine":51,"toLine":51}""", """d.md {"heading":"Long"}"""],
            results.Select(hit => $"{hit.GetProperty("documentName")} {hit.GetProperty("place").GetRawText()}").Order(StringComparer.Ordinal));
        Assert.Contains($"needle {new string('b', 200)}", results.Select(hit => hit.GetProperty("text").GetString()));
    }

    [Fact]
    public async Task Name_and_heading_belong_to_every_part()
    {
        await using var model = await FakeModel.StartAsync();
        await using var api = await postgres.StartApiAsync();
        var cookie = await SignInToNewTenantAsync(api);
        var (first, second) = (new string('a', 1_100), new string('b', 200));
        await AddAsync(api, cookie, "vpn-access_guide.md", $"# Recovery\n\n{first}\n\n{second}");
        await WorkAsync(model);

        foreach (var query in new[] { "vpn", "guide", "VPN-access_guide.md", "recovery" })
        {
            Assert.Equal(2, HitsOf(await SearchAsync(api, cookie, query)).Count);
        }

        Assert.Contains($"vpn-access_guide.md\n# Recovery\n\n{first}", model.Embedded.SelectMany(texts => texts));
        Assert.Contains($"vpn-access_guide.md\nRecovery\n{second}", model.Embedded.SelectMany(texts => texts));
    }

    [Theory]
    [InlineData("too few")]
    [InlineData("too many")]
    [InlineData("too short")]
    [InlineData("not a number")]
    [InlineData("infinite")]
    [InlineData("zero")]
    [InlineData("not JSON")]
    [InlineData("error")]
    public async Task Useless_answer_of_the_model_leaves_the_search_by_words(string answer)
    {
        await using var model = await FakeModel.StartAsync();
        await using var api = await postgres.StartApiAsync(model.EmbeddingSettings());
        var cookie = await SignInToNewTenantAsync(api);
        await AddAsync(api, cookie, "plan.txt", "the recovery plan");
        await WorkAsync(model);
        model.Behavior = async context =>
        {
            var count = (await FakeModel.ReadTextsAsync(context)).Length;
            switch (answer)
            {
                case "not JSON":
                    await context.Response.WriteAsync("<html></html>");
                    break;
                case "error":
                    context.Response.StatusCode = 500;
                    break;
                default:
                    var vector = new float[answer == "too short" ? 1023 : 1024];
                    Array.Fill(vector, answer == "zero" ? 0 : 1);
                    vector[7] = answer switch { "not a number" => float.NaN, "infinite" => float.PositiveInfinity, _ => vector[7] };
                    await FakeModel.WriteVectorsAsync(context, [.. Enumerable.Repeat(vector, answer switch { "too few" => count - 1, "too many" => count + 1, _ => count })]);
                    break;
            }
        };

        var result = await SearchAsync(api, cookie, "recovery");
        var late = await AddAsync(api, cookie, "late.txt", "the late plan");
        await WorkAsync(model);

        Assert.False(result.GetProperty("meaningSearched").GetBoolean());
        Assert.Equal(["plan.txt Words"], HitsOf(result));
        Assert.Equal("Ready", await api.StateOfAsync(cookie, late));
        Assert.Equal(["late.txt Words"], HitsOf(await SearchAsync(api, cookie, "late")));

        // It comes back, and so does the search by meaning, for the waiting document too.
        model.Behavior = null;
        model.Meanings["late"] = [1];
        await WorkAsync(model);
        Assert.Equal(["late.txt Words+Meaning"], HitsOf(await SearchAsync(api, cookie, "late")));
    }

    [Fact]
    public async Task Model_that_is_off_leaves_the_search_by_words()
    {
        await using var api = await postgres.StartApiAsync("--Ai:Endpoint", "http://127.0.0.1:1/v1", "--Ai:EmbeddingModel", "none");
        var cookie = await SignInToNewTenantAsync(api);
        await AddAsync(api, cookie, "plan.txt", "the recovery plan");
        await postgres.ProcessDocumentsAsync();

        var result = await SearchAsync(api, cookie, "recovery");

        Assert.False(result.GetProperty("meaningSearched").GetBoolean());
        Assert.Equal(["plan.txt Words"], HitsOf(result));
    }

    [Fact]
    public async Task Slow_model_is_given_ten_seconds()
    {
        await using var model = await FakeModel.StartAsync();
        model.Behavior = context => Task.Delay(Timeout.Infinite, context.RequestAborted);
        await using var api = await postgres.StartApiAsync(model.EmbeddingSettings());
        var cookie = await SignInToNewTenantAsync(api);
        await AddAsync(api, cookie, "plan.txt", "the recovery plan");
        await postgres.ProcessDocumentsAsync();

        var started = Stopwatch.GetTimestamp();
        var result = await SearchAsync(api, cookie, "recovery");

        Assert.InRange(Stopwatch.GetElapsedTime(started).TotalSeconds, 9, 20);
        Assert.False(result.GetProperty("meaningSearched").GetBoolean());
        Assert.Equal(["plan.txt Words"], HitsOf(result));
    }

    // Some models fail on single texts. That must not keep the others from being found.
    [Fact]
    public async Task Text_that_the_model_cannot_take_holds_up_no_other()
    {
        await using var model = await FakeModel.StartAsync();
        await WorkAsync(model);
        model.Embedded.Clear();
        model.Behavior = async context =>
        {
            context.Request.EnableBuffering();
            var texts = await FakeModel.ReadTextsAsync(context);
            context.Request.Body.Position = 0;
            if (texts.Any(text => text.Contains("poison", StringComparison.Ordinal)))
            {
                context.Response.StatusCode = 500;
                return;
            }

            await model.EmbedAsync(context);
        };
        await using var api = await postgres.StartApiAsync();
        var cookie = await SignInToNewTenantAsync(api);
        await AddAsync(api, cookie, "a.md", string.Join("\n", Enumerable.Range(1, 40).Select(number => $"# Part {number}\n{(number == 3 ? "poison" : "harmless")}")));

        await WorkAsync(model);

        Assert.Equal(39, model.Embedded.Sum(texts => texts.Length));
    }

    [Fact]
    public async Task Another_model_embeds_everything_again()
    {
        await using var model = await FakeModel.StartAsync();
        model.Meanings["question"] = [1];
        model.Meanings["the answer"] = [1];
        await using var before = await postgres.StartApiAsync(model.EmbeddingSettings("before"));
        await using var after = await postgres.StartApiAsync(model.EmbeddingSettings("after"));
        var cookie = await SignInToNewTenantAsync(before);
        await AddAsync(before, cookie, "a.txt", "the answer");
        await WorkAsync(model, "before");

        Assert.Equal(["a.txt Meaning"], HitsOf(await SearchAsync(before, cookie, "question")));
        // Vectors of another model point somewhere else, so they are not compared.
        Assert.Empty(HitsOf(await SearchAsync(after, cookie, "question")));

        await WorkAsync(model, "after");
        Assert.Equal(["a.txt Meaning"], HitsOf(await SearchAsync(after, cookie, "question")));
        Assert.Empty(HitsOf(await SearchAsync(before, cookie, "question")));
    }

    [Fact]
    public async Task Document_is_found_by_words_before_it_is_embedded_and_never_after_its_deletion()
    {
        await using var model = await FakeModel.StartAsync();
        model.Meanings["emergency"] = [1];
        await using var api = await postgres.StartApiAsync(model.EmbeddingSettings());
        var cookie = await SignInToNewTenantAsync(api);
        var id = await AddAsync(api, cookie, "plan.txt", "emergency plan");

        Assert.Empty(HitsOf(await SearchAsync(api, cookie, "emergency")));
        await postgres.ProcessDocumentsAsync();
        Assert.Equal(["plan.txt Words"], HitsOf(await SearchAsync(api, cookie, "emergency")));
        await WorkAsync(model);
        Assert.Equal(["plan.txt Words+Meaning"], HitsOf(await SearchAsync(api, cookie, "emergency")));

        // Processing again replaces the chunks, and their new versions wait for the model again.
        await postgres.ExecuteAsync("""UPDATE documents."Documents" SET "Status" = 'Pending' WHERE "Id" = $1""", id);
        await postgres.ProcessDocumentsAsync();
        Assert.Equal(["plan.txt Words"], HitsOf(await SearchAsync(api, cookie, "emergency")));
        await WorkAsync(model);

        using var deleted = await api.SendAsync(HttpMethod.Delete, $"{Documents}/{id}", cookie);
        Assert.Empty(HitsOf(await SearchAsync(api, cookie, "emergency")));
        Assert.Equal(0, await postgres.ExecuteAsync("""DELETE FROM documents."Chunks" WHERE "DocumentId" = $1""", id));
    }

    [Fact]
    public async Task Document_deleted_or_replaced_during_the_embedding_gets_no_late_vector()
    {
        await using var model = await FakeModel.StartAsync();
        await WorkAsync(model);
        model.Meanings["secret"] = [1];
        await using var api = await postgres.StartApiAsync(model.EmbeddingSettings());
        var cookie = await SignInToNewTenantAsync(api);
        var gone = await AddAsync(api, cookie, "gone.txt", "secret one");
        var replaced = await AddAsync(api, cookie, "replaced.txt", "secret two");
        await postgres.ProcessDocumentsAsync();
        model.Behavior = async context =>
        {
            // Would wait for the worker if that kept the rows locked during the answer.
            await postgres.ExecuteAsync("""DELETE FROM documents."Documents" WHERE "Id" = $1""", gone);
            await postgres.ExecuteAsync("""UPDATE documents."Documents" SET "Status" = 'Pending' WHERE "Id" = $1""", replaced);
            await postgres.ProcessDocumentsAsync();
            model.Behavior = null;
            await model.EmbedAsync(context);
        };

        await using (var services = ServicesWith(model))
        await using (var scope = services.CreateAsyncScope())
        {
            Assert.Equal(WorkResult.Processed, await scope.ServiceProvider.GetRequiredService<EmbeddingWorker>().EmbedNextAsync(16, Cancellation));
        }

        Assert.Equal(["replaced.txt Words"], HitsOf(await SearchAsync(api, cookie, "secret")));
        await WorkAsync(model);
        Assert.Equal(["replaced.txt Words+Meaning"], HitsOf(await SearchAsync(api, cookie, "secret")));
    }

    [Fact]
    public async Task Better_match_of_another_tenant_stays_invisible()
    {
        await using var model = await FakeModel.StartAsync();
        model.Meanings["salary list"] = [1];
        model.Meanings["weak"] = [1, 1];
        await using var api = await postgres.StartApiAsync(model.EmbeddingSettings());
        var owner = await SignInToNewTenantAsync(api);
        var other = await SignInToNewTenantAsync(api);
        var empty = await SignInToNewTenantAsync(api);
        for (var number = 1; number <= 12; number++)
        {
            await AddAsync(api, other, $"theirs {number}.txt", $"salary list, salary list {number}");
        }

        await AddAsync(api, owner, "mine.txt", "a weak match for a list");
        await WorkAsync(model);

        Assert.Equal(["mine.txt Words+Meaning"], HitsOf(await SearchAsync(api, owner, "salary list")));
        Assert.Empty(HitsOf(await SearchAsync(api, empty, "salary list")));
        Assert.All(HitsOf(await SearchAsync(api, other, "salary list")), hit => Assert.StartsWith("theirs", hit));
    }

    [Fact]
    public async Task Documents_from_before_the_search_are_found_after_the_migration()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        var tenant = new TenantId(Guid.NewGuid());
        await using var services = new ServiceCollection().AddLogging().AddDocumentsModule(connectionString).BuildServiceProvider();
        await using var scope = services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<DocumentsDbContext>();
        await database.GetService<IMigrator>().MigrateAsync("AddWorkerTurns", Cancellation);
        await database.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO documents."Documents" ("Id", "TenantId", "Name", "Kind", "SizeBytes", "Hash", "Status", "Language", "SectionCount", "Attempts")
            SELECT gen_random_uuid(), {tenant.Value}, name, 'Markdown', 1, name::bytea, 'Ready', 'tr', 2, 1 FROM unnest(ARRAY['old.md', 'older.md']) AS name;
            INSERT INTO documents."Sections" ("DocumentId", "Number", "Heading", "Text") SELECT "Id", 1, 'Eski', '# Eski' FROM documents."Documents";
            INSERT INTO documents."Sections" ("DocumentId", "Number", "Heading", "Text") SELECT "Id", 2, 'Yedek', E'## Yedek\nYEDEKLER SIRAYLA ALINIR' FROM documents."Documents"
            """,
            Cancellation);

        // Twice, because an operator may do so.
        await PostgresFixture.RunAsync(connectionString, "migrate");
        await PostgresFixture.RunAsync(connectionString, "migrate");

        var found = await scope.ServiceProvider.GetRequiredService<IDocumentSearch>().SearchAsync(tenant, "sırayla", Cancellation);
        Assert.Equal(["old.md Yedek", "older.md Yedek"], found.Results.Select(hit => $"{hit.DocumentName} {hit.Place.Heading}").Order(StringComparer.Ordinal));
        Assert.Equal(2, await database.Chunks.CountAsync(Cancellation));
    }

    public static TheoryData<string> OddQueries =>
    [
        "\"recovery", "'recovery' OR 1=1; --", "recovery & | ! ( ) <-> :*", "recovery\\", "re\0covery", "recovery \uD83D\uDD25", "-recovery", "recovery/plan",
        "\uFEFFrecovery", "<b>recovery</b>", "recovery " + new string('ş', 291), "recovery " + string.Concat(Enumerable.Repeat("a b ", 72)),
    ];

    [Theory]
    [MemberData(nameof(OddQueries))]
    public async Task Odd_query_is_only_text(string query)
    {
        await using var model = await FakeModel.StartAsync();
        await using var api = await postgres.StartApiAsync(model.EmbeddingSettings());
        var cookie = await SignInToNewTenantAsync(api);
        await AddAsync(api, cookie, "plan.txt", "the recovery plan");
        await AddAsync(api, cookie, "other.txt", "unrelated");
        await WorkAsync(model);

        Assert.Equal(["plan.txt Words"], HitsOf(await SearchAsync(api, cookie, query)));
    }

    [Theory]
    [InlineData("?!.,;")]
    [InlineData("\uD83D\uDD25")]
    [InlineData("\0")]
    [InlineData("the and is")]
    [InlineData("ve bu İÇİN ASLINDA")]
    public async Task Query_without_a_word_that_means_something_matches_nothing(string query)
    {
        await using var model = await FakeModel.StartAsync();
        await using var api = await postgres.StartApiAsync(model.EmbeddingSettings());
        var cookie = await SignInToNewTenantAsync(api);
        await AddAsync(api, cookie, "tr.txt", "ve bu yedek için aslında the and is?!.,;");
        await AddAsync(api, cookie, "en.txt", "the disk and the backup is for ve bu için aslında \uD83D\uDD25");
        await AddAsync(api, cookie, "unknown.txt", "the and ve bu");
        await WorkAsync(model);

        Assert.Empty(HitsOf(await SearchAsync(api, cookie, query)));
    }

    [Theory]
    [InlineData("sızıntı", "tr.txt")]
    [InlineData("SIZINTI", "tr.txt")]
    [InlineData("istanbul", "en.txt", "tr.txt")]
    [InlineData("İSTANBUL", "en.txt", "tr.txt")]
    [InlineData("ISTANBUL", "en.txt", "tr.txt")]
    [InlineData("info", "tr.txt", "unknown.txt")]
    [InlineData("INFO", "tr.txt", "unknown.txt")]
    [InlineData("Işık", "tr.txt")]
    [InlineData("oturum", "tr.txt")] // the document says "oturumların"
    [InlineData("restart", "en.txt")] // the document says "restarted"
    [InlineData("IP", "tr.txt")]
    [InlineData("E1042", "unknown.txt")]
    public async Task Words_are_found_in_every_form(string query, params string[] expected)
    {
        await using var api = await postgres.StartApiAsync();
        var cookie = await SignInToNewTenantAsync(api);
        await AddAsync(api, cookie, "tr.txt", "INFO İstanbul sunucusunda TCP/IP için SIZINTI var, ışık yanıyor ve oturumların çoğu boşta");
        await AddAsync(api, cookie, "en.txt", "The server in ISTANBUL was restarted after the failure");
        await AddAsync(api, cookie, "unknown.txt", "INFO E1042");
        await postgres.ProcessDocumentsAsync();

        Assert.Equal(expected, HitsOf(await SearchAsync(api, cookie, query)).Select(hit => hit.Split(' ')[0]).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Query_has_between_1_and_300_characters()
    {
        await using var api = await postgres.StartApiAsync();
        var cookie = await SignInToNewTenantAsync(api);

        foreach (var query in new[] { null, "", "  \n ", new string('a', 301) })
        {
            using var english = await PostAsync(api, cookie, query);
            using var turkish = await PostAsync(api, cookie, query, "tr");

            Assert.Equal((HttpStatusCode.BadRequest, HttpStatusCode.BadRequest), (english.StatusCode, turkish.StatusCode));
            Assert.StartsWith("The search", (await english.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("detail").GetString());
            Assert.StartsWith("Arama", (await turkish.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("detail").GetString());
        }

        Assert.Empty(HitsOf(await SearchAsync(api, cookie, $"  {new string('a', 300)}  ")));
    }

    [Fact]
    public async Task Searches_have_their_own_rate_limit()
    {
        await using var api = await postgres.StartApiAsync("--RateLimit:SearchesPerMinute", "1");
        var cookie = await SignInToNewTenantAsync(api);

        await SearchAsync(api, cookie, "first");
        using var second = await PostAsync(api, cookie, "second");

        Assert.Equal(HttpStatusCode.TooManyRequests, second.StatusCode);
        Assert.Equal(HttpStatusCode.OK, await api.StatusOfAsync(Documents, cookie));
    }

    [Fact]
    public async Task Log_contains_no_query_and_no_text()
    {
        var directory = Directory.CreateTempSubdirectory("opsmind-log-");
        var file = Path.Combine(directory.FullName, "log.txt");
        await using var model = await FakeModel.StartAsync();

        await using (var api = await postgres.StartApiAsync(
            [
                .. model.EmbeddingSettings(),
                "--Serilog:MinimumLevel:Default", "Verbose", "--Serilog:MinimumLevel:Override:Microsoft.AspNetCore", "Verbose",
                "--Serilog:MinimumLevel:Override:Microsoft.EntityFrameworkCore", "Verbose", "--Serilog:WriteTo:0:Name", "File", "--Serilog:WriteTo:0:Args:path", file,
            ]))
        {
            var cookie = await SignInToNewTenantAsync(api);
            await AddAsync(api, cookie, "a.txt", "payroll-text");
            await WorkAsync(model);
            Assert.Single(HitsOf(await SearchAsync(api, cookie, "payroll")));
            model.Behavior = context =>
            {
                context.Response.StatusCode = 400;
                return context.Response.WriteAsync("""{"error":{"message":"cannot embed payroll"}}""");
            };
            Assert.Single(HitsOf(await SearchAsync(api, cookie, "payroll")));
        }

        var log = await File.ReadAllTextAsync(file, Cancellation);
        directory.Delete(recursive: true);

        Assert.Contains(Search, log);
        Assert.Contains("plainto_tsquery", log);
        Assert.Contains("The embedding model is not available", log);
        Assert.DoesNotContain("payroll", log, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Tenants_take_turns_and_parallel_workers_embed_nothing_twice()
    {
        await using var model = await FakeModel.StartAsync();
        await WorkAsync(model);
        model.Embedded.Clear();
        await using var api = await postgres.StartApiAsync();
        var many = await SignInToNewTenantAsync(api);
        var few = await SignInToNewTenantAsync(api);
        await AddAsync(api, many, "many.md", string.Join("\n", Enumerable.Range(1, 40).Select(number => $"# Part {number}\ntext")));
        await AddAsync(api, few, "few.txt", "text");
        await postgres.ProcessDocumentsAsync();

        await Task.WhenAll(Enumerable.Range(1, 3).Select(_ => WorkAsync(model)));

        Assert.Equal(["many.md 16", "few.txt 1", "many.md 16", "many.md 8"], model.Embedded.Select(texts => $"{texts[0].Split('\n')[0]} {texts.Length}"));
    }

    [Fact]
    public async Task Slow_model_does_not_hold_up_new_documents()
    {
        await using var model = await FakeModel.StartAsync();
        await using var api = await postgres.StartApiAsync();
        var cookie = await SignInToNewTenantAsync(api);
        await AddAsync(api, cookie, "first.txt", "first");
        var asked = new TaskCompletionSource();
        model.Behavior = context =>
        {
            asked.TrySetResult();
            return Task.Delay(Timeout.Infinite, context.RequestAborted);
        };
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        await using var services = ServicesWith(model);

        var work = DocumentsModule.ProcessAsync(services, once: false, Guid.NewGuid(), _ => { }, stop.Token);
        await asked.Task.WaitAsync(TimeSpan.FromSeconds(10), Cancellation);
        var second = await AddAsync(api, cookie, "second.txt", "second");
        for (var wait = 0; wait < 100 && await api.StateOfAsync(cookie, second) != "Ready"; wait++)
        {
            await Task.Delay(100, Cancellation);
        }

        Assert.Equal("Ready", await api.StateOfAsync(cookie, second));
        Assert.False(work.IsCompleted);
        await stop.CancelAsync();
        Assert.True(await work.WaitAsync(TimeSpan.FromSeconds(10), Cancellation));
    }

    // The worker is a process of its own, so this shows that the settings reach it.
    [Fact]
    public async Task Command_embeds_with_the_settings_it_was_given()
    {
        await using var model = await FakeModel.StartAsync();
        model.Meanings["question"] = [1];
        model.Meanings["the answer"] = [1];
        await using var api = await postgres.StartApiAsync(model.EmbeddingSettings());
        var cookie = await SignInToNewTenantAsync(api);
        await AddAsync(api, cookie, "a.txt", "the answer");

        await PostgresFixture.RunAsync(postgres.ConnectionString, ["process-documents", "--once", .. model.EmbeddingSettings()]);

        Assert.Equal(["a.txt Meaning"], HitsOf(await SearchAsync(api, cookie, "question")));
    }

    private static readonly JsonSerializerOptions _readable = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static Task<Guid> AddAsync(RunningApi api, string cookie, string name, string text) => api.AddDocumentAsync(cookie, name, Encoding.UTF8.GetBytes(text));

    private static async Task<JsonElement> SearchAsync(RunningApi api, string cookie, string query)
    {
        using var response = await PostAsync(api, cookie, query);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
    }

    private static Task<HttpResponseMessage> PostAsync(RunningApi api, string cookie, string? query, string language = "en") =>
        api.SendAsync(HttpMethod.Post, Search, cookie, JsonContent.Create(new { query }), language);

    private static List<string> HitsOf(JsonElement result) =>
        [.. result.GetProperty("results").EnumerateArray()
            .Select(hit => $"{hit.GetProperty("documentName")} {string.Join('+', hit.GetProperty("matchedBy").EnumerateArray().Select(match => match.GetString()))}")];

    private async Task<string> SignInToNewTenantAsync(RunningApi api) => await api.SignInAsync(await postgres.CreateUserAsync(await postgres.CreateTenantAsync()));

    /// <summary>Does everything that waits, like the worker does: reading and embedding.</summary>
    private async Task WorkAsync(FakeModel model, string name = "fake-embedding")
    {
        await using var services = ServicesWith(model, name);
        Assert.True(await DocumentsModule.ProcessAsync(services, once: true, Guid.NewGuid(), _ => { }, Cancellation));
    }

    private ServiceProvider ServicesWith(FakeModel model, string name = "fake-embedding")
    {
        var services = new ServiceCollection().AddLogging().AddDocumentsModule(postgres.ConnectionString);
        DocumentEmbedder.AddModels(services, new ConfigurationBuilder().AddCommandLine(model.EmbeddingSettings(name)).Build());
        return services.BuildServiceProvider();
    }
}

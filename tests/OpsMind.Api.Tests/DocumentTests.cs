using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.Server.Kestrel.Core.Features;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using OpsMind.BuildingBlocks;
using OpsMind.Modules.Documents;
using OpsMind.Modules.Documents.Tests;
using static OpsMind.Api.Tests.DocumentRequests;

namespace OpsMind.Api.Tests;

[Collection(PostgresCollection.Name)]
public sealed class DocumentTests(PostgresFixture postgres)
{
    private const string Turkish = "Şifre değişikliği için ığüşöç İĞÜŞÖÇ";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public static TheoryData<string, string, byte[], string> EveryType => new()
    {
        { "Kılavuz.PDF", "Pdf", SampleFiles.Pdf("", Turkish), """{"page":2}""" },
        { "Çalışma planı.docx", "Docx", SampleFiles.Docx(SampleFiles.Paragraph(Turkish, "Balk1")), $$"""{"heading":"{{Turkish}}"}""" },
        { "ağ.md", "Markdown", Encoding.UTF8.GetBytes(Turkish), """{"heading":""}""" },
        { "sunucu %20 100%.log", "Text", Encoding.UTF8.GetBytes($"\n{Turkish}\0\n"), """{"fromLine":1,"toLine":2}""" },
    };

    [Theory]
    [MemberData(nameof(EveryType), DisableDiscoveryEnumeration = true)]
    public async Task Uploaded_file_becomes_sections(string name, string kind, byte[] content, string place)
    {
        await using var api = await postgres.StartApiAsync();
        var cookie = await SignInToNewTenantAsync(api);

        using var response = await api.UploadAsync(cookie, name, content);
        var uploaded = await response.Content.ReadAsStringAsync(Cancellation);
        var document = JsonDocument.Parse(uploaded).RootElement;
        var id = document.GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(
            ["id", "name", "kind", "sizeBytes", "status", "failure", "language", "sections", "uploadedAtUtc", "uploadedBy"],
            document.EnumerateObject().Select(property => property.Name));
        Assert.Equal((name, kind, content.Length), (document.GetProperty("name").GetString(), document.GetProperty("kind").GetString(), document.GetProperty("sizeBytes").GetInt32()));
        Assert.Equal($"[{uploaded}]", (await api.GetJsonAsync(Documents, cookie)).GetRawText());
        Assert.Equal("Pending", await api.StateOfAsync(cookie, id));
        Assert.Empty(await api.TextsOfAsync(cookie, id));

        await postgres.ProcessDocumentsAsync();

        document = await api.GetDocumentAsync(cookie, id);
        Assert.Equal(("Ready", "tr", 1), (await api.StateOfAsync(cookie, id), document.GetProperty("language").GetString(), document.GetProperty("sections").GetInt32()));
        var section = Assert.Single((await api.GetJsonAsync($"{Documents}/{id}/sections", cookie)).EnumerateArray());
        Assert.Equal(["number", "place", "text"], section.EnumerateObject().Select(property => property.Name));
        Assert.Equal(1, section.GetProperty("number").GetInt32());
        Assert.Equal(Turkish, section.GetProperty("text").GetString());
        Assert.True(JsonElement.DeepEquals(JsonDocument.Parse(place).RootElement, section.GetProperty("place")), section.GetProperty("place").GetRawText());
    }

    [Fact]
    public async Task Newest_document_comes_first_and_failures_are_named()
    {
        await using var api = await postgres.StartApiAsync();
        var cookie = await SignInToNewTenantAsync(api);

        await api.AddDocumentAsync(cookie, "encrypted.pdf", SampleFiles.EncryptedPdf("secret"));
        await api.AddDocumentAsync(cookie, "scan.pdf", SampleFiles.Pdf(""));
        await api.AddDocumentAsync(cookie, "sheet.docx", SampleFiles.Zip(("xl/workbook.xml", "<workbook/>")));
        await api.AddDocumentAsync(cookie, "empty.txt", []);
        await postgres.ProcessDocumentsAsync();

        Assert.Equal(
            ["empty.txt Failed NoText", "sheet.docx Failed Unreadable", "scan.pdf Failed NoText", "encrypted.pdf Failed Unreadable"],
            (await api.GetJsonAsync(Documents, cookie)).EnumerateArray()
                .Select(document => $"{document.GetProperty("name")} {document.GetProperty("status")} {document.GetProperty("failure")}"));
    }

    [Fact]
    public async Task Same_file_is_stored_once_per_tenant()
    {
        await using var api = await postgres.StartApiAsync();
        var tenant = await postgres.CreateTenantAsync();
        var cookie = await api.SignInAsync(await postgres.CreateUserAsync(tenant));
        var content = "the same text"u8.ToArray();

        // At once, because looking first and storing later would let both through. Below HTTP, which admits only two at a time.
        var results = await Task.WhenAll(Enumerable.Range(1, 5).Select(async number =>
        {
            await using var scope = api.Services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<IDocuments>().UploadAsync(new TenantId(tenant), uploader: null, $"copy {number}.txt", content, Cancellation);
        }));
        using var again = await api.UploadAsync(cookie, "copy 6.txt", content);
        var known = await again.Content.ReadAsStringAsync(Cancellation);

        Assert.Single(results, result => result.Outcome == UploadOutcome.Created);
        Assert.Equal(4, results.Count(result => result.Outcome == UploadOutcome.Exists));
        Assert.Single(results.Select(result => result.Document).Distinct());
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Equal($"[{known}]", (await api.GetJsonAsync(Documents, cookie)).GetRawText());

        await api.AddDocumentAsync(await SignInToNewTenantAsync(api), "copy.txt", content);
    }

    [Fact]
    public async Task Uploader_is_the_user_of_the_session()
    {
        await using var api = await postgres.StartApiAsync();
        var tenant = await postgres.CreateTenantAsync();
        var (first, second) = (await postgres.CreateUserAsync(tenant, "Ada First"), await postgres.CreateUserAsync(tenant, "Ada Second"));
        var (firstCookie, secondCookie) = (await api.SignInAsync(first), await api.SignInAsync(second));

        var mine = await api.AddDocumentAsync(firstCookie, "mine.txt", "mine"u8.ToArray());
        var theirs = await api.AddDocumentAsync(secondCookie, "theirs.txt", "theirs"u8.ToArray());
        using var again = await api.UploadAsync(secondCookie, "again.txt", "mine"u8.ToArray());

        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Equal((1, 1), (await CountAsync(mine, first), await CountAsync(theirs, second)));
        Assert.Equal(["Ada Second", "Ada First"], await UploadersAsync());
        Assert.DoesNotContain("uploaderId", (await api.GetJsonAsync(Documents, firstCookie)).GetRawText(), StringComparison.OrdinalIgnoreCase);

        // An account of another tenant stays unnamed, even when a document points to it.
        var stranger = await postgres.CreateUserAsync(await postgres.CreateTenantAsync(), "Ada Stranger");
        await postgres.ExecuteAsync(
            """UPDATE documents."Documents" SET "UploadedBy" = (SELECT "Id" FROM identity."Accounts" WHERE "Email" = $2) WHERE "Id" = $1""", mine, stranger);
        Assert.Equal(["Ada Second", null], await UploadersAsync());

        async Task<string?[]> UploadersAsync() =>
            [.. (await api.GetJsonAsync(Documents, firstCookie)).EnumerateArray().Select(document => document.GetProperty("uploadedBy").GetString())];

        Task<int> CountAsync(Guid document, string email) => postgres.ExecuteAsync(
            """
            UPDATE documents."Documents" SET "Name" = "Name"
            WHERE "Id" = $1 AND "UploadedBy" = (SELECT "Id" FROM identity."Accounts" WHERE "Email" = $2)
            """,
            document,
            email);
    }

    [Fact]
    public async Task Documents_of_another_tenant_look_like_missing_ones()
    {
        await using var api = await postgres.StartApiAsync();
        var owner = await SignInToNewTenantAsync(api);
        var stranger = await SignInToNewTenantAsync(api);
        var id = await api.AddDocumentAsync(owner, "plan.txt", "the plan"u8.ToArray());
        await postgres.ProcessDocumentsAsync();

        Assert.Empty((await api.GetJsonAsync(Documents, stranger)).EnumerateArray());
        foreach (var (method, suffix) in new[] { (HttpMethod.Get, "/sections"), (HttpMethod.Delete, "") })
        {
            using var foreign = await api.SendAsync(method, $"{Documents}/{id}{suffix}", stranger);
            using var missing = await api.SendAsync(method, $"{Documents}/{Guid.NewGuid()}{suffix}", stranger);

            Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
            Assert.Equal(await SessionRequests.BodyWithoutTraceIdAsync(missing), await SessionRequests.BodyWithoutTraceIdAsync(foreign));
        }

        Assert.Equal(["the plan"], await api.TextsOfAsync(owner, id));
    }

    [Fact]
    public async Task Deleted_document_leaves_nothing_behind()
    {
        await using var api = await postgres.StartApiAsync();
        var cookie = await SignInToNewTenantAsync(api);
        var id = await api.AddDocumentAsync(cookie, "old.txt", "old text"u8.ToArray());
        await postgres.ProcessDocumentsAsync();

        using var deleted = await api.SendAsync(HttpMethod.Delete, $"{Documents}/{id}", cookie);
        using var again = await api.SendAsync(HttpMethod.Delete, $"{Documents}/{id}", cookie);

        Assert.Equal((HttpStatusCode.NoContent, HttpStatusCode.NotFound), (deleted.StatusCode, again.StatusCode));
        Assert.Equal(HttpStatusCode.NotFound, await api.StatusOfAsync($"{Documents}/{id}/sections", cookie));
        Assert.Equal(0, await postgres.ExecuteAsync("""DELETE FROM documents."Files" WHERE "DocumentId" = $1""", id));
        Assert.Equal(0, await postgres.ExecuteAsync("""DELETE FROM documents."Sections" WHERE "DocumentId" = $1""", id));
        await api.AddDocumentAsync(cookie, "old.txt", "old text"u8.ToArray());
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    [InlineData("../plan.txt")]
    [InlineData("C:\\plan.txt")]
    [InlineData("plan\0.txt")]
    [InlineData("plan\n.txt")]
    [InlineData("plan\u202Etxt.pdf")]
    [InlineData("plan\u200B.txt")]
    [InlineData("plan\U000E0041.txt")]
    [InlineData("\uFFFE.txt")]
    public async Task Unusable_name_is_refused(string? name)
    {
        await using var api = await postgres.StartApiAsync();
        var cookie = await api.SignInAsync(await postgres.CreateUserAsync(PostgresFixture.TenantB));

        using var turkish = await api.UploadAsync(cookie, name, "text"u8.ToArray(), "tr");
        using var tooLong = await api.UploadAsync(cookie, $"{new string('a', 252)}.txt", "text"u8.ToArray());

        Assert.Equal((HttpStatusCode.BadRequest, HttpStatusCode.BadRequest), (turkish.StatusCode, tooLong.StatusCode));
        Assert.StartsWith("Dosya adı", await DetailOfAsync(turkish));
        Assert.StartsWith("The file name", await DetailOfAsync(tooLong));
    }

    public static TheoryData<string, byte[]> WrongTypes => new()
    {
        { "program.exe", "MZ"u8.ToArray() },
        { "no extension", "text"u8.ToArray() },
        { "renamed.pdf", "MZ\u0090"u8.ToArray() },
        { "renamed.docx", SampleFiles.Pdf("text") },
        { "old.docx", [0xD0, 0xCF, 0x11, 0xE0] },
        { "renamed.txt", SampleFiles.Pdf("text") },
        { "renamed.md", SampleFiles.Zip(("a", "a")) },
        { "windows-1254.txt", [0xFE, 0xFD, 0xF0] },
    };

    [Theory]
    [MemberData(nameof(WrongTypes), DisableDiscoveryEnumeration = true)]
    public async Task Unsupported_or_renamed_file_is_refused(string name, byte[] content)
    {
        await using var api = await postgres.StartApiAsync();
        var cookie = await SignInToNewTenantAsync(api);

        using var english = await api.UploadAsync(cookie, name, content);
        using var turkish = await api.UploadAsync(cookie, name, content, "tr");

        Assert.Equal((HttpStatusCode.UnsupportedMediaType, HttpStatusCode.UnsupportedMediaType), (english.StatusCode, turkish.StatusCode));
        Assert.StartsWith("Only PDF", await DetailOfAsync(english));
        Assert.StartsWith("Yalnızca PDF", await DetailOfAsync(turkish));
        Assert.Empty((await api.GetJsonAsync(Documents, cookie)).EnumerateArray());
    }

    [Fact]
    public async Task Only_the_upload_may_be_large_and_raw()
    {
        await using var api = await postgres.StartApiAsync();
        var cookie = await SignInToNewTenantAsync(api);
        var largest = new byte[20 * 1024 * 1024];
        Array.Fill(largest, (byte)'x');

        var id = await api.AddDocumentAsync(cookie, "largest.txt", largest);
        using var tooLarge = await api.UploadAsync(cookie, "larger.txt", [.. largest, (byte)'x']);
        using var form = await api.UploadAsync(cookie, "form.txt", "a=b"u8.ToArray(), type: "application/x-www-form-urlencoded");
        using var rawSession = await api.SendAsync(HttpMethod.Post, SessionRequests.Session, content: Raw(2));
        using var rawBelow = await api.SendAsync(HttpMethod.Post, $"{Documents}/{id}", cookie, Raw(2));
        using var largeJson = await api.SendAsync(
            HttpMethod.Post, SessionRequests.Session, content: JsonContent.Create(new { email = new string('a', 1024 * 1024), password = "" }));

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, tooLarge.StatusCode);
        Assert.Equal("The file is larger than 20 MB.", await DetailOfAsync(tooLarge));
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, form.StatusCode);
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, rawSession.StatusCode);
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, rawBelow.StatusCode);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, largeJson.StatusCode);

        await postgres.ProcessDocumentsAsync();
        Assert.Equal("Failed TooLong", await api.StateOfAsync(cookie, id));

        static ByteArrayContent Raw(int length) => new(new byte[length]) { Headers = { ContentType = new("application/octet-stream") } };
    }

    [Theory]
    [InlineData(499, 1)]
    [InlineData(1, (1024L * 1024 * 1024) - 3)]
    public async Task Quota_of_the_tenant_ends_uploads(int documents, long bytesEach)
    {
        await using var api = await postgres.StartApiAsync();
        var tenant = await postgres.CreateTenantAsync();
        var cookie = await api.SignInAsync(await postgres.CreateUserAsync(tenant));
        await postgres.ExecuteAsync(
            """
            INSERT INTO documents."Documents" ("Id", "TenantId", "Name", "Kind", "SizeBytes", "Hash", "Status", "SectionCount", "Attempts")
            SELECT gen_random_uuid(), $1, 'filler', 'Text', $3, int4send(number), 'Ready', 0, 0 FROM generate_series(1, $2) AS number
            """,
            tenant, documents, bytesEach);

        await api.AddDocumentAsync(cookie, "last.txt", "123"u8.ToArray());
        using var english = await api.UploadAsync(cookie, "over.txt", "4"u8.ToArray());
        using var turkish = await api.UploadAsync(cookie, "over.txt", "4"u8.ToArray(), "tr");
        using var known = await api.UploadAsync(cookie, "again.txt", "123"u8.ToArray());

        Assert.Equal((HttpStatusCode.Conflict, HttpStatusCode.Conflict, HttpStatusCode.OK), (english.StatusCode, turkish.StatusCode, known.StatusCode));
        Assert.StartsWith("There is no room", await DetailOfAsync(english));
        Assert.StartsWith("Yeni belge için yer kalmadı", await DetailOfAsync(turkish));
        await api.AddDocumentAsync(await SignInToNewTenantAsync(api), "other tenant.txt", "4"u8.ToArray());
    }

    [Fact]
    public async Task Uploads_have_their_own_rate_limit()
    {
        await using var api = await postgres.StartApiAsync("--RateLimit:UploadsPerMinute", "1");
        var cookie = await SignInToNewTenantAsync(api);

        await api.AddDocumentAsync(cookie, "first.txt", "first"u8.ToArray());
        using var second = await api.UploadAsync(cookie, "second.txt", "second"u8.ToArray());

        Assert.Equal(HttpStatusCode.TooManyRequests, second.StatusCode);
        Assert.Equal(HttpStatusCode.OK, await api.StatusOfAsync(Documents, cookie));
    }

    [Fact]
    public async Task Largest_file_may_come_in_chunks()
    {
        await using var api = await postgres.StartApiAsync();
        var cookie = await SignInToNewTenantAsync(api);
        var largest = new byte[DocumentsModule.MaxFileBytes];
        Array.Fill(largest, (byte)'y');

        using var accepted = await SendInChunksAsync(largest);
        using var refused = await SendInChunksAsync([.. largest, (byte)'y']);
        using var deleted = await api.SendAsync(HttpMethod.Delete, $"{Documents}/{(await accepted.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("id")}", cookie);

        Assert.Equal((HttpStatusCode.Created, HttpStatusCode.RequestEntityTooLarge), (accepted.StatusCode, refused.StatusCode));
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        async Task<HttpResponseMessage> SendInChunksAsync(byte[] content)
        {
            using var request = UploadRequest(cookie, new StreamContent(new MemoryStream(content)));
            request.Headers.TransferEncodingChunked = true;
            return await api.Client.SendAsync(request, Cancellation);
        }
    }

    [Fact]
    public async Task Running_uploads_are_limited_per_tenant_and_in_total()
    {
        await using var api = await postgres.StartApiAsync();
        using var release = new SemaphoreSlim(0);
        var running = new List<Task<HttpResponseMessage>>();
        var tenants = new List<string>();

        for (var tenant = 1; tenant <= 3; tenant++)
        {
            tenants.Add(await SignInToNewTenantAsync(api));
            await StartUploadAsync(tenants[^1]);
            await StartUploadAsync(tenants[^1]);
            if (tenant == 1)
            {
                using var third = await api.UploadAsync(tenants[0], "third.txt", "third"u8.ToArray());
                Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);
                Assert.StartsWith("Other files", await DetailOfAsync(third));
            }
        }

        var other = await SignInToNewTenantAsync(api);
        using (var seventh = await api.UploadAsync(other, "seventh.txt", "seventh"u8.ToArray(), "tr"))
        {
            Assert.Equal(HttpStatusCode.TooManyRequests, seventh.StatusCode);
            Assert.StartsWith("Şu anda", await DetailOfAsync(seventh));
        }

        release.Release(running.Count);
        foreach (var upload in running)
        {
            using var response = await upload;
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        await api.AddDocumentAsync(other, "seventh.txt", "seventh"u8.ToArray());

        // Returns when the server reads the body: it asks for it only after the upload was admitted.
        async Task StartUploadAsync(string cookie)
        {
            var body = new WaitingContent(release);
            var request = UploadRequest(cookie, body);
            request.Headers.ExpectContinue = true;
            running.Add(api.Client.SendAsync(request, Cancellation));
            await body.Started.WaitAsync(TimeSpan.FromSeconds(10), Cancellation);
        }
    }

    [Fact]
    public async Task Slow_upload_is_ended()
    {
        MinDataRate? rate = null;
        await using var api = await postgres.StartApiAsync(postgres.ConnectionString, ["--RateLimit:UploadSeconds", "1"], app => app.Use(async (context, next) =>
        {
            await next(context);
            rate = context.Features.Get<IHttpMinRequestBodyDataRateFeature>()?.MinDataRate;
        }));
        var cookie = await SignInToNewTenantAsync(api);

        // A plain socket, because HttpClient waits for the end of its own body before it shows the answer.
        using var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, api.Client.BaseAddress!.Port, Cancellation);
        await client.GetStream().WriteAsync(
            Encoding.ASCII.GetBytes(
                $"POST {Documents} HTTP/1.1\r\nHost: 127.0.0.1\r\nCookie: {cookie}\r\nX-File-Name: a.txt\r\nAccept-Language: en\r\n"
                + "Content-Type: application/octet-stream\r\nContent-Length: 1000\r\n\r\nbegin"),
            Cancellation);
        using var reader = new StreamReader(client.GetStream());
        var response = await reader.ReadToEndAsync(Cancellation).WaitAsync(TimeSpan.FromSeconds(10), Cancellation);

        Assert.StartsWith("HTTP/1.1 408", response);
        Assert.Contains("The upload took too long", response);
        // Kestrel enforces the rate; waiting for its grace period would only slow the tests down.
        Assert.Equal((10 * 1024, TimeSpan.FromSeconds(10)), (rate!.BytesPerSecond, rate.GracePeriod));
    }

    [Fact]
    public async Task Log_contains_no_file_name_or_content()
    {
        var directory = Directory.CreateTempSubdirectory("opsmind-log-");
        var file = Path.Combine(directory.FullName, "log.txt");

        await using (var api = await postgres.StartApiAsync(
            "--Serilog:MinimumLevel:Default", "Debug", "--Serilog:MinimumLevel:Override:Microsoft.AspNetCore", "Debug", "--Serilog:MinimumLevel:Override:Microsoft.EntityFrameworkCore", "Debug",
            "--Serilog:WriteTo:0:Name", "File", "--Serilog:WriteTo:0:Args:path", file))
        {
            var cookie = await SignInToNewTenantAsync(api);
            var id = await api.AddDocumentAsync(cookie, "payroll-name.txt", "payroll-content"u8.ToArray());
            using var refused = await api.UploadAsync(cookie, "payroll-name.exe", "payroll-content"u8.ToArray());
            await postgres.ProcessDocumentsAsync();
            Assert.Equal(["payroll-content"], await api.TextsOfAsync(cookie, id));
        }

        var log = await File.ReadAllTextAsync(file, Cancellation);
        directory.Delete(recursive: true);

        Assert.Contains(Documents, log);
        Assert.Contains("documents.\"Files\"", log.Replace("\\\"", "\"").Replace("\\u0022", "\""));
        Assert.DoesNotContain("payroll", log, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Service_is_not_ready_without_the_documents_schema()
    {
        var database = await postgres.CreateDatabaseAsync();
        await PostgresFixture.RunAsync(database, "migrate");
        await using (var connection = new NpgsqlConnection(database))
        {
            await connection.OpenAsync(Cancellation);
            await using var drop = new NpgsqlCommand("DROP SCHEMA documents CASCADE", connection);
            await drop.ExecuteNonQueryAsync(Cancellation);
        }

        await using var api = await postgres.StartApiAsync(database, []);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, await api.StatusOfAsync("/health/ready", cookie: null));
    }

    private static HttpRequestMessage UploadRequest(string cookie, HttpContent content)
    {
        content.Headers.ContentType = new("application/octet-stream");
        return new HttpRequestMessage(HttpMethod.Post, Documents)
        {
            Content = content,
            Headers = { { "Cookie", cookie }, { "X-File-Name", "file.txt" }, { "Accept-Language", "en" } },
        };
    }

    private static async Task<string?> DetailOfAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("detail").GetString();

    private async Task<string> SignInToNewTenantAsync(RunningApi api) => await api.SignInAsync(await postgres.CreateUserAsync(await postgres.CreateTenantAsync()));

    /// <summary>A body that is announced, started and then held back.</summary>
    private sealed class WaitingContent(SemaphoreSlim release) : HttpContent
    {
        private static int _number;

        private readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task Started => _started.Task;

        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context)
        {
            await stream.WriteAsync(Encoding.UTF8.GetBytes($"{Interlocked.Increment(ref _number):D8}"), Cancellation);
            await stream.FlushAsync(Cancellation);
            _started.SetResult();
            await release.WaitAsync(Cancellation);
            await stream.WriteAsync("end"u8.ToArray(), Cancellation);
        }

        protected override bool TryComputeLength(out long length)
        {
            length = 11;
            return true;
        }
    }
}

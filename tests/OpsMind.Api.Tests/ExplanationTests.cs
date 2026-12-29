using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http;

namespace OpsMind.Api.Tests;

public sealed class ExplanationTests
{
    private const string Path = "/api/v1/incidents/INC-2041/explanation";
    private const string Good = """{"answerable":true,"sentences":[{"text":"Ödeme adımı zaman aşımına uğradı.","evidence":["E05"]}]}""";
    private const string FromTheFuture = """{"answerable":true,"sentences":[{"text":"Bağlantılar boşta bekliyor.","evidence":["E14"]}]}""";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Answer_is_shown_with_its_evidence()
    {
        await using var model = await FakeModel.StartAsync(Good);
        await using var api = await RunningApi.StartAsync(null, model.Settings);

        var answer = await AskAsync(api, "14:08", "Ne oldu?");

        Assert.Equal("Answered", answer.GetProperty("outcome").GetString());
        var sentence = Assert.Single(answer.GetProperty("sentences").EnumerateArray());
        Assert.Equal("Ödeme adımı zaman aşımına uğradı.", sentence.GetProperty("text").GetString());
        Assert.Equal(["INC-2041-E05"], sentence.GetProperty("evidenceIds").EnumerateArray().Select(id => id.GetString()));
        Assert.Contains("\"explanations\":true", await api.Client.GetStringAsync(SessionRequests.Session, Cancellation));
    }

    // The product promise: the model cannot use what nobody knew yet.
    [Fact]
    public async Task Model_never_sees_evidence_from_after_the_moment()
    {
        await using var model = await FakeModel.StartAsync(Good, Good);
        await using var api = await RunningApi.StartAsync(null, model.Settings);

        await AskAsync(api, "14:08", null);
        await AskAsync(api, "14:21", null);

        Assert.Contains("E05 14:08", model.Prompts[0]);
        Assert.DoesNotContain("E06", model.Prompts[0]);
        Assert.DoesNotContain("14:09", model.Prompts[0]);
        Assert.Contains("The cause is NOT known", model.Prompts[0]);
        Assert.Contains("E14 14:21", model.Prompts[1]);
        Assert.Contains("SUPPORTED", model.Prompts[1]);
    }

    [Fact]
    public async Task Invented_evidence_gets_one_more_attempt()
    {
        await using var model = await FakeModel.StartAsync(FromTheFuture, Good);
        await using var api = await RunningApi.StartAsync(null, model.Settings);

        Assert.Equal("Answered", (await AskAsync(api, "14:08", null)).GetProperty("outcome").GetString());
        Assert.Equal(2, model.Prompts.Count);
    }

    [Fact]
    public async Task Answer_that_stays_invented_is_discarded()
    {
        await using var model = await FakeModel.StartAsync(FromTheFuture, "not even JSON");
        await using var api = await RunningApi.StartAsync(null, model.Settings);

        var answer = await AskAsync(api, "14:08", null);

        Assert.Equal("Discarded", answer.GetProperty("outcome").GetString());
        Assert.Empty(answer.GetProperty("sentences").EnumerateArray());
    }

    [Fact]
    public async Task Unreachable_model_is_explained_and_leaves_the_analysis_alone()
    {
        await using var api = await RunningApi.StartAsync(null, "--Ai:Endpoint", "http://127.0.0.1:1/v1", "--Ai:Model", "none");

        using var response = await PostAsync(api, Path, new { at = "2026-11-17T14:08:00Z" });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("Dil modeline", (await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("detail").GetString());
        Assert.Equal(HttpStatusCode.OK, await api.StatusOfAsync("/api/v1/incidents/INC-2041/analysis?at=2026-11-17T14:08:00Z", cookie: null));
        Assert.Equal(HttpStatusCode.OK, await api.StatusOfAsync("/health/ready", cookie: null));
    }

    [Theory]
    [InlineData(500, "broken")]
    [InlineData(200, "")]
    [InlineData(200, "<html></html>")]
    [InlineData(200, "[]")]
    [InlineData(200, "{}")]
    [InlineData(200, """{"id":"1","object":"chat.completion","created":0,"model":"fake","choices":[]}""")]
    [InlineData(200, null)] // the connection breaks
    [InlineData(302, "")]
    public async Task Misbehaving_model_server_is_an_unavailable_model(int status, string? body)
    {
        await using var model = await FakeModel.StartAsync(async context =>
        {
            context.Response.StatusCode = status;
            context.Response.ContentType = "application/json";
            context.Response.Headers.Location = "http://127.0.0.1:1/elsewhere";
            if (body is null)
            {
                context.Abort();
                return;
            }

            await context.Response.WriteAsync(body);
        });
        await using var api = await RunningApi.StartAsync(null, model.Settings);

        using var response = await PostAsync(api, Path, new { at = "2026-11-17T14:08:00Z" });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task Too_many_waiting_questions_are_refused_and_the_others_are_answered()
    {
        var arrived = new SemaphoreSlim(0);
        var release = new TaskCompletionSource();
        await using var model = await FakeModel.StartAsync(async context =>
        {
            arrived.Release();
            await release.Task;
            await context.Response.WriteAsJsonAsync(new
            {
                id = "1", @object = "chat.completion", created = 0, model = "fake",
                choices = new[] { new { index = 0, finish_reason = "stop", message = new { role = "assistant", content = Good } } },
            });
        });
        await using var api = await RunningApi.StartAsync(null, model.Settings);
        Task<HttpResponseMessage> Ask() => PostAsync(api, Path, new { at = "2026-11-17T14:08:00Z" });

        var questions = Enumerable.Range(0, 5).Select(_ => Ask()).ToList();
        await arrived.WaitAsync(Cancellation);
        for (var i = 0; i < 2; i++)
        {
            var first = await Task.WhenAny(questions);
            Assert.Equal(HttpStatusCode.TooManyRequests, (await first).StatusCode);
            questions.Remove(first);
        }

        release.SetResult();
        foreach (var question in questions)
        {
            Assert.Equal(HttpStatusCode.OK, (await question).StatusCode);
        }
    }

    [Fact]
    public async Task Invalid_requests_never_reach_the_model()
    {
        await using var model = await FakeModel.StartAsync();
        await using var api = await RunningApi.StartAsync(null, model.Settings);
        const string at = "2026-11-17T14:08:00Z";

        foreach (var (path, body, expected) in new (string, object, HttpStatusCode)[]
        {
            (Path, new { at = "14:08" }, HttpStatusCode.BadRequest),
            (Path, new { }, HttpStatusCode.BadRequest),
            (Path, new { at, question = "  " }, HttpStatusCode.BadRequest),
            (Path, new { at, question = new string('a', 301) }, HttpStatusCode.BadRequest),
            ("/api/v1/incidents/INC-0000/explanation", new { at }, HttpStatusCode.NotFound),
            ("/api/v1/incidents/INC-3007/explanation", new { at }, HttpStatusCode.NotFound), // another tenant
        })
        {
            using var response = await PostAsync(api, path, body);
            Assert.Equal(expected, response.StatusCode);
        }

        Assert.Empty(model.Prompts);
    }

    [Fact]
    public async Task Without_a_model_the_endpoint_does_not_exist()
    {
        await using var api = await RunningApi.StartAsync();

        using var response = await PostAsync(api, Path, new { at = "2026-11-17T14:08:00Z" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static async Task<JsonElement> AskAsync(RunningApi api, string time, string? question)
    {
        using var response = await PostAsync(api, Path, new { at = $"2026-11-17T{time}:00Z", question });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
    }

    private static Task<HttpResponseMessage> PostAsync(RunningApi api, string path, object body) => api.Client.PostAsJsonAsync(path, body, Cancellation);
}

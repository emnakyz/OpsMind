using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace OpsMind.Api.Tests;

// Speaks the OpenAI-compatible protocol of a local model server, so that the whole path is tested except the model itself.
internal sealed class FakeModel : IAsyncDisposable
{
    private readonly WebApplication _app;
    private readonly Queue<string> _answers;

    private FakeModel(WebApplication app, IEnumerable<string> answers)
    {
        _app = app;
        _answers = new Queue<string>(answers);
    }

    /// <summary>What the model was told, one text per request.</summary>
    public List<string> Prompts { get; } = [];

    public string[] Settings => ["--Ai:Endpoint", $"{_app.Urls.Single()}/v1", "--Ai:Model", "fake"];

    public static async Task<FakeModel> StartAsync(params string[] answers)
    {
        var builder = WebApplication.CreateBuilder(["--urls", "http://127.0.0.1:0"]);
        builder.Logging.ClearProviders();
        var app = builder.Build();
        var model = new FakeModel(app, answers);
        app.MapPost("/v1/chat/completions", model.AnswerAsync);
        await app.StartAsync(TestContext.Current.CancellationToken);
        return model;
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private async Task<IResult> AnswerAsync(HttpRequest request)
    {
        var body = await request.ReadFromJsonAsync<JsonElement>();
        Prompts.Add(string.Join("\n", body.GetProperty("messages").EnumerateArray().Select(message => message.GetProperty("content").ToString())));
        return Results.Json(new
        {
            id = "1",
            @object = "chat.completion",
            created = 0,
            model = "fake",
            choices = new[] { new { index = 0, finish_reason = "stop", message = new { role = "assistant", content = _answers.Dequeue() } } },
        });
    }
}

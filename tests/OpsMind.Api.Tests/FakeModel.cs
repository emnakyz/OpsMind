using System.Runtime.InteropServices;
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
    private int _unknownTexts;

    private FakeModel(WebApplication app, IEnumerable<string> answers)
    {
        _app = app;
        _answers = new Queue<string>(answers);
    }

    /// <summary>What the model was told, one text per request.</summary>
    public List<string> Prompts { get; } = [];

    public string[] Settings => ["--Ai:Endpoint", $"{_app.Urls.Single()}/v1", "--Ai:Model", "fake"];

    /// <summary>Replaces every answer, for a server that misbehaves.</summary>
    public RequestDelegate? Behavior { get; set; }

    /// <summary>
    /// The directions of texts that contain the key. The missing numbers up to 1,024 are zero. Every other text gets a direction of its own, so its meaning is like no other.
    /// </summary>
    public Dictionary<string, float[]> Meanings { get; } = [];

    /// <summary>The texts that were embedded, one list per request.</summary>
    public List<string[]> Embedded { get; } = [];

    public string[] EmbeddingSettings(string model = "fake-embedding") => ["--Ai:Endpoint", $"{_app.Urls.Single()}/v1", "--Ai:EmbeddingModel", model];

    /// <summary>A server that misbehaves in the given way.</summary>
    public static async Task<FakeModel> StartAsync(RequestDelegate behavior)
    {
        var model = await StartAsync();
        model.Behavior = behavior;
        return model;
    }

    public static async Task<FakeModel> StartAsync(params string[] answers)
    {
        var builder = WebApplication.CreateBuilder(["--urls", "http://127.0.0.1:0"]);
        builder.Logging.ClearProviders();
        var app = builder.Build();
        var model = new FakeModel(app, answers);
        app.MapPost("/v1/chat/completions", context => model.Behavior?.Invoke(context) ?? model.AnswerAsync(context));
        app.MapPost("/v1/embeddings", context => model.Behavior?.Invoke(context) ?? model.EmbedAsync(context));
        await app.StartAsync(TestContext.Current.CancellationToken);
        return model;
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    public static Task WriteAnswerAsync(HttpContext context, string content) => context.Response.WriteAsJsonAsync(new
    {
        id = "1",
        @object = "chat.completion",
        created = 0,
        model = "fake",
        choices = new[] { new { index = 0, finish_reason = "stop", message = new { role = "assistant", content } } },
    });

    /// <summary>Answers with the given vectors, whatever the texts were.</summary>
    public static Task WriteVectorsAsync(HttpContext context, params float[][] vectors) => context.Response.WriteAsJsonAsync(new
    {
        @object = "list",
        model = "fake",
        // The client asks for this form, which can also carry numbers that JSON cannot.
        data = vectors.Select((vector, index) => new { @object = "embedding", index, embedding = Convert.ToBase64String(MemoryMarshal.AsBytes(vector.AsSpan())) }),
        usage = new { prompt_tokens = 1, total_tokens = 1 },
    });

    public static async Task<string[]> ReadTextsAsync(HttpContext context) =>
        [.. (await context.Request.ReadFromJsonAsync<JsonElement>()).GetProperty("input").EnumerateArray().Select(text => text.GetString()!)];

    public async Task EmbedAsync(HttpContext context)
    {
        var texts = await ReadTextsAsync(context);
        Embedded.Add(texts);
        await WriteVectorsAsync(context, [.. texts.Select(VectorOf)]);
    }

    private float[] VectorOf(string text)
    {
        var vector = new float[1024];
        if (Meanings.FirstOrDefault(meaning => text.Contains(meaning.Key, StringComparison.Ordinal)).Value is { } known)
        {
            known.CopyTo(vector, 0);
        }
        else
        {
            vector[10 + (_unknownTexts++ % 1000)] = 1;
        }

        return vector;
    }

    private async Task AnswerAsync(HttpContext context)
    {
        var body = await context.Request.ReadFromJsonAsync<JsonElement>();
        Prompts.Add(string.Join("\n", body.GetProperty("messages").EnumerateArray().Select(message => message.GetProperty("content").ToString())));
        await WriteAnswerAsync(context, _answers.Dequeue());
    }
}

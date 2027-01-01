using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace OpsMind.Api.Tests;

internal static class DocumentRequests
{
    public const string Documents = "/api/v1/documents";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    /// <summary>Uploads like the web client does.</summary>
    /// <param name="name">Null leaves the header out.</param>
    public static async Task<HttpResponseMessage> UploadAsync(
        this RunningApi api, string cookie, string? name, byte[] content, string language = "en", string type = "application/octet-stream")
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Documents) { Content = new ByteArrayContent(content) };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue(type);
        // A refused size is answered before the body is sent. Otherwise the closed connection can hide the answer.
        request.Headers.ExpectContinue = content.Length > 20 * 1024 * 1024;
        request.Headers.Add("Cookie", cookie);
        request.Headers.Add("Accept-Language", language);
        if (name is not null)
        {
            request.Headers.Add("X-File-Name", Uri.EscapeDataString(name));
        }

        return await api.Client.SendAsync(request, Cancellation);
    }

    /// <summary>Uploads a new document and returns its identifier.</summary>
    public static async Task<Guid> AddDocumentAsync(this RunningApi api, string cookie, string name, byte[] content)
    {
        using var response = await api.UploadAsync(cookie, name, content);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("id").GetGuid();
    }

    public static async Task<JsonElement> GetDocumentAsync(this RunningApi api, string cookie, Guid id) =>
        (await api.GetJsonAsync(Documents, cookie)).EnumerateArray().Single(document => document.GetProperty("id").GetGuid() == id);

    /// <summary>The status, followed by the failure if there is one.</summary>
    public static async Task<string> StateOfAsync(this RunningApi api, string cookie, Guid id)
    {
        var document = await api.GetDocumentAsync(cookie, id);
        return $"{document.GetProperty("status")} {document.GetProperty("failure")}".Trim();
    }

    public static async Task<List<string?>> TextsOfAsync(this RunningApi api, string cookie, Guid id) =>
        [.. (await api.GetJsonAsync($"{Documents}/{id}/sections", cookie)).EnumerateArray().Select(section => section.GetProperty("text").GetString())];
}

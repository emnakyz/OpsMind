using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace OpsMind.Api.Tests;

// The session cookie is passed by hand: a cookie container does not send Secure cookies to the plain HTTP address of the test host.
internal static class SessionRequests
{
    public const string Session = "/api/v1/session";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public static async Task<HttpResponseMessage> SendAsync(
        this RunningApi api, HttpMethod method, string path, string? cookie = null, HttpContent? content = null, string language = "en")
    {
        using var request = new HttpRequestMessage(method, path) { Content = content };
        request.Headers.Add("Accept-Language", language);
        if (cookie is not null)
        {
            request.Headers.Add("Cookie", cookie);
        }

        return await api.Client.SendAsync(request, Cancellation);
    }

    public static Task<HttpResponseMessage> TrySignInAsync(this RunningApi api, string? email, string? password, string language = "en", string? cookie = null) =>
        api.SendAsync(HttpMethod.Post, Session, cookie, JsonContent.Create(new { email, password }), language);

    /// <summary>Signs in and returns the cookie for the following requests.</summary>
    public static async Task<string> SignInAsync(this RunningApi api, string email, string? cookie = null)
    {
        using var response = await api.TrySignInAsync(email, PostgresFixture.Password, cookie: cookie);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return CookieOf(response);
    }

    public static string CookieOf(HttpResponseMessage response) => response.Headers.GetValues("Set-Cookie").Last().Split(';')[0];

    public static async Task<HttpStatusCode> StatusOfAsync(this RunningApi api, string path, string? cookie)
    {
        using var response = await api.SendAsync(HttpMethod.Get, path, cookie);
        return response.StatusCode;
    }

    public static async Task<JsonElement> GetJsonAsync(this RunningApi api, string path, string? cookie)
    {
        using var response = await api.SendAsync(HttpMethod.Get, path, cookie);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
    }

    public static async Task<string> BodyWithoutTraceIdAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadFromJsonAsync<Dictionary<string, JsonElement>>(Cancellation);
        body!.Remove("traceId");
        return JsonSerializer.Serialize(body);
    }
}

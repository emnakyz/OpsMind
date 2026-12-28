using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace OpsMind.Api.Tests;

public sealed class ApiHostTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    public async Task Health_endpoints_return_200(string path)
    {
        await using var api = await RunningApi.StartAsync();

        using var response = await api.Client.GetAsync(path, Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task OpenApi_document_describes_the_incident_endpoints()
    {
        await using var api = await RunningApi.StartAsync();

        var document = await api.Client.GetStringAsync("/openapi/v1.json", Cancellation);

        Assert.Contains("/api/v1/incidents/{id}/analysis", document);
        Assert.Contains("\"TurningPoint\"", document);
    }

    [Fact]
    public async Task Unknown_route_returns_problem_details_with_security_headers()
    {
        await using var api = await RunningApi.StartAsync();

        using var response = await api.Client.GetAsync("/no-such-route", Cancellation);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        AssertSecurityHeaders(response);
    }

    [Fact]
    public async Task Unhandled_exception_does_not_leak_details_and_keeps_security_headers()
    {
        await using var api = await RunningApi.StartAsync(app =>
            app.MapGet("/boom", string () => throw new InvalidOperationException("internal detail")), "--environment", "Production");

        using var response = await api.Client.GetAsync("/boom", Cancellation);
        var body = await response.Content.ReadAsStringAsync(Cancellation);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.DoesNotContain("internal detail", body);
        Assert.DoesNotContain(nameof(InvalidOperationException), body);
        AssertSecurityHeaders(response);
    }

    [Fact]
    public async Task Requests_over_the_limit_are_rejected_but_health_stays_available()
    {
        await using var api = await RunningApi.StartAsync(app => app.MapGet("/ping", () => "pong"), "--RateLimit:PermitsPerMinute", "2");

        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 3; i++)
        {
            using var response = await api.Client.GetAsync("/ping", Cancellation);
            statuses.Add(response.StatusCode);
        }

        using var health = await api.Client.GetAsync("/health/live", Cancellation);

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.TooManyRequests], statuses);
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
    }

    [Fact]
    public async Task Request_for_a_foreign_host_name_is_rejected()
    {
        await using var api = await RunningApi.StartAsync();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/health/live");
        request.Headers.Host = "attacker.example";

        using var response = await api.Client.SendAsync(request, Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Oversized_request_body_is_rejected()
    {
        await using var api = await RunningApi.StartAsync(app => app.MapPost("/echo", async (HttpRequest request) =>
        {
            await request.Body.CopyToAsync(Stream.Null, request.HttpContext.RequestAborted);
        }));
        using var content = new ByteArrayContent(new byte[(1024 * 1024) + 1]);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");

        using var response = await api.Client.PostAsync("/echo", content, Cancellation);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    private static void AssertSecurityHeaders(HttpResponseMessage response)
    {
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Contains("default-src 'none'", response.Headers.GetValues("Content-Security-Policy").Single());
        Assert.False(response.Headers.Contains("Server"));
    }
}

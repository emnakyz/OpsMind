using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace OpsMind.Api.Tests;

public sealed class IncidentEndpointsTests
{
    private const string MainIncident = "/api/v1/incidents/INC-2041";
    private const string IncidentOfOtherTenant = "INC-3007";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task List_contains_only_incidents_of_the_configured_tenant()
    {
        await using var api = await RunningApi.StartAsync();

        var incidents = await api.Client.GetFromJsonAsync<JsonElement>("/api/v1/incidents", Cancellation);
        var ids = incidents.EnumerateArray().Select(incident => incident.GetProperty("id").GetString()).ToList();

        Assert.Contains("INC-2041", ids);
        Assert.DoesNotContain(IncidentOfOtherTenant, ids);
    }

    [Theory]
    [InlineData("replay", "tr")]
    [InlineData("replay", "en")]
    [InlineData("turning-points", "tr")]
    [InlineData("turning-points", "en")]
    [InlineData("analysis?at=2026-12-31T00:00:00Z", "tr")]
    [InlineData("analysis?at=2026-12-31T00:00:00Z", "en")]
    public async Task Incident_of_another_tenant_looks_exactly_like_a_missing_one(string resource, string language)
    {
        await using var api = await RunningApi.StartAsync();
        api.Client.DefaultRequestHeaders.Add("Accept-Language", language);

        using var foreign = await api.Client.GetAsync($"/api/v1/incidents/{IncidentOfOtherTenant}/{resource}", Cancellation);
        using var missing = await api.Client.GetAsync($"/api/v1/incidents/INC-0000/{resource}", Cancellation);

        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(await BodyWithoutTraceId(missing), await BodyWithoutTraceId(foreign));
        Assert.Equal([language], foreign.Content.Headers.ContentLanguage);
        Assert.Equal([language], missing.Content.Headers.ContentLanguage);
    }

    [Theory]
    [InlineData("2026-11-17T14:05:00Z", "InsufficientEvidence")]
    [InlineData("2026-11-17T17:05:00%2B03:00", "InsufficientEvidence")]
    [InlineData("2026-11-17T14:40:00Z", "CauseSupported")]
    public async Task Analysis_depends_on_the_requested_moment(string at, string expectedOutcome)
    {
        await using var api = await RunningApi.StartAsync();

        var analysis = await api.Client.GetFromJsonAsync<JsonElement>($"{MainIncident}/analysis?at={at}", Cancellation);

        Assert.Equal(expectedOutcome, analysis.GetProperty("outcome").GetString());
        Assert.Equal("RuleBasedDemo", analysis.GetProperty("mode").GetString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("?at=yesterday")]
    [InlineData("?at=01/02/2026")]
    [InlineData("?at=2026-11-17T14:40:00")]
    public async Task Analysis_without_a_valid_moment_is_a_client_error(string query)
    {
        await using var api = await RunningApi.StartAsync();

        using var response = await api.Client.GetAsync($"{MainIncident}/analysis{query}", Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public void Host_does_not_start_without_a_tenant() =>
        Assert.Throws<ArgumentException>(() => ApiHost.Build(["--contentRoot", AppContext.BaseDirectory, "--Demo:TenantId", Guid.Empty.ToString()]));

    private static async Task<string> BodyWithoutTraceId(HttpResponseMessage response)
    {
        var body = await response.Content.ReadFromJsonAsync<Dictionary<string, JsonElement>>(Cancellation);
        body!.Remove("traceId");
        return JsonSerializer.Serialize(body);
    }
}

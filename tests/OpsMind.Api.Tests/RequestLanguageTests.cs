using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using OpsMind.BuildingBlocks;

namespace OpsMind.Api.Tests;

public sealed class RequestLanguageTests
{
    private const string TurkishTitle = "Sipariş tamamlama istekleri yavaş ve HTTP 503 hatası veriyor";
    private const string EnglishTitle = "Checkout requests are slow and fail with HTTP 503";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(null, "tr")]
    [InlineData("tr", "tr")]
    [InlineData("tr-TR", "tr")]
    [InlineData("en", "en")]
    [InlineData("EN", "en")]
    [InlineData("en-US", "en")]
    [InlineData("en-US,en;q=0.9,tr;q=0.8", "en")]
    [InlineData("en;q=0.5,tr;q=0.9", "tr")]
    [InlineData("de-DE,en;q=0.5", "en")] // the best supported one, not the default
    [InlineData("de", "tr")]
    [InlineData("*", "tr")]
    [InlineData("", "tr")]
    [InlineData("en;q=high", "tr")]
    [InlineData(";;,=,/", "tr")]
    [InlineData(";;,=, ../../en", "en")] // the parser skips what it cannot read and keeps the valid tag
    public async Task Language_is_negotiated_from_the_header(string? header, string expected)
    {
        await using var api = await RunningApi.StartAsync();

        using var response = await GetAsync(api, "/api/v1/incidents/INC-2041/replay", header);
        var replay = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(expected == "tr" ? TurkishTitle : EnglishTitle, replay.GetProperty("incident").GetProperty("title").GetString());
        AssertLanguageHeaders(response, expected);
    }

    [Fact]
    public async Task Query_string_and_cookie_do_not_choose_the_language()
    {
        await using var api = await RunningApi.StartAsync();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/incidents?culture=en&ui-culture=en");
        request.Headers.Add("Cookie", ".AspNetCore.Culture=c=en|uic=en");

        using var response = await api.Client.SendAsync(request, Cancellation);

        AssertLanguageHeaders(response, "tr");
    }

    [Theory]
    [InlineData("tr", "'at' sorgu parametresi, saat dilimi farkı içeren bir ISO 8601 zaman damgası olmalıdır.")]
    [InlineData("en", "The query parameter 'at' must be an ISO 8601 timestamp with an offset.")]
    public async Task Invalid_moment_is_explained_in_the_requested_language(string language, string expected)
    {
        await using var api = await RunningApi.StartAsync();

        using var response = await GetAsync(api, "/api/v1/incidents/INC-2041/analysis?at=yesterday", language);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(expected, problem.GetProperty("detail").GetString());
        AssertLanguageHeaders(response, language);
    }

    [Fact]
    public async Task Shared_signal_has_a_translated_label_next_to_its_identifier()
    {
        await using var api = await RunningApi.StartAsync();

        using var response = await GetAsync(api, "/api/v1/incidents/INC-2041/analysis?at=2026-11-17T14:40:00Z", "tr");
        var analysis = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        var shared = analysis.GetProperty("similarIncidents")[0].GetProperty("sharedSignals")[0];

        Assert.Equal("deployment", shared.GetProperty("signal").GetString());
        Assert.Equal("Yeni sürüm dağıtıldı", shared.GetProperty("label").GetString());
    }

    // Turkish writes 1.5 as 1,5 and lowers "I" to "ı"; neither may reach parsing, formatting or comparisons.
    [Theory]
    [InlineData("tr")]
    [InlineData("en")]
    public async Task Language_does_not_change_how_values_are_parsed_or_formatted(string language)
    {
        await using var api = await RunningApi.StartAsync(app => app.MapGet("/culture", (double value) =>
            $"{value}|{double.Parse("2.5", CultureInfo.CurrentCulture)}|{"ID".ToLower(CultureInfo.CurrentCulture)}|{"id".ToUpper(CultureInfo.CurrentCulture)}"));

        using var response = await GetAsync(api, "/culture?value=1.5", language);

        Assert.Equal("1.5|2.5|id|ID", await response.Content.ReadAsStringAsync(Cancellation));
    }

    [Fact]
    public async Task Server_error_still_states_its_language()
    {
        await using var api = await RunningApi.StartAsync(app =>
            app.MapGet("/boom", string () => throw new InvalidOperationException()), "--environment", "Production");

        using var response = await GetAsync(api, "/boom", "en");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        AssertLanguageHeaders(response, "en");
    }

    [Theory]
    [InlineData("en", "en")]
    [InlineData("EN-gb", "en")]
    [InlineData("tr", "tr")]
    [InlineData("eng", "tr")]
    [InlineData("", "tr")]
    [InlineData(null, "tr")]
    public void Unknown_language_tag_resolves_to_the_default(string? tag, string expected) =>
        Assert.Equal(expected, Language.Resolve(tag).Code);

    private static async Task<HttpResponseMessage> GetAsync(RunningApi api, string path, string? acceptLanguage)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);

        if (acceptLanguage is not null)
        {
            Assert.True(request.Headers.TryAddWithoutValidation("Accept-Language", acceptLanguage));
        }

        return await api.Client.SendAsync(request, Cancellation);
    }

    private static void AssertLanguageHeaders(HttpResponseMessage response, string expected)
    {
        Assert.Equal([expected], response.Content.Headers.ContentLanguage);
        Assert.Equal(["Accept-Language"], response.Headers.Vary);
    }
}

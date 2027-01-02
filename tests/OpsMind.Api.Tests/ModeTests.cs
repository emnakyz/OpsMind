using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.Extensions.Configuration;

namespace OpsMind.Api.Tests;

// The choice between demo and accounts at startup. Needs no database.
public sealed class ModeTests
{
    private const string ValidConnection = "Host=127.0.0.1;Port=1;Database=opsmind";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Demo_has_no_accounts()
    {
        await using var api = await RunningApi.StartAsync();

        var session = await api.Client.GetStringAsync(SessionRequests.Session, Cancellation);
        using var signIn = await api.Client.PostAsJsonAsync(SessionRequests.Session, new { email = "a@example.com", password = "any" }, Cancellation);
        using var form = await api.Client.PostAsync(SessionRequests.Session, new FormUrlEncodedContent([]), Cancellation);
        using var signOut = await api.Client.DeleteAsync(SessionRequests.Session, Cancellation);

        Assert.Equal("""{"mode":"Demo","user":null,"explanations":false,"answers":false}""", session);
        Assert.Equal(HttpStatusCode.NotFound, signIn.StatusCode);
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, form.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, signOut.StatusCode);
        Assert.False(signOut.Headers.Contains("Set-Cookie"));
    }

    [Theory]
    [InlineData("GET", "")]
    [InlineData("POST", "")]
    [InlineData("GET", "/6f0f3b52-7c1e-4d0a-9a55-2f6c1b7e4d10/sections")]
    [InlineData("DELETE", "/6f0f3b52-7c1e-4d0a-9a55-2f6c1b7e4d10")]
    public async Task Demo_has_no_documents(string method, string path)
    {
        await using var api = await RunningApi.StartAsync();
        using var content = new ByteArrayContent([1]) { Headers = { ContentType = new("application/octet-stream") } };

        using var response = await api.SendAsync(new HttpMethod(method), DocumentRequests.Documents + path, content: method == "POST" ? content : null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Demo_has_no_search()
    {
        await using var model = await FakeModel.StartAsync();
        await using var api = await RunningApi.StartAsync(null, model.EmbeddingSettings());

        using var response = await api.Client.PostAsJsonAsync("/api/v1/search", new { query = "anything" }, Cancellation);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Demo_has_no_answers_from_documents()
    {
        await using var model = await FakeModel.StartAsync();
        await using var api = await RunningApi.StartAsync(null, model.Settings);

        using var response = await api.Client.PostAsJsonAsync("/api/v1/answers", new { question = "anything" }, Cancellation);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("""{"mode":"Demo","user":null,"explanations":true,"answers":false}""", await api.Client.GetStringAsync(SessionRequests.Session, Cancellation));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("secret-value")]
    [InlineData("Host=127.0.0.1;Password=secret-value")]
    [InlineData("Database=opsmind;Password=secret-value")]
    [InlineData("Host=127.0.0.1;Database=opsmind;Port=secret-value")]
    [InlineData("Host=127.0.0.1;Database=opsmind;Unknown=secret-value")]
    public void Broken_connection_string_stops_the_start_and_is_not_repeated(string value)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => Build("--ConnectionStrings:OpsMind", value, "--environment", "Development"));

        Assert.DoesNotContain("secret-value", exception.ToString());
    }

    // A present key is a request for accounts, whatever is wrong with its value.
    [Theory]
    [InlineData("""{ "ConnectionStrings": { "OpsMind": null } }""")]
    [InlineData("""{ "ConnectionStrings": { "OpsMind": { "Host": "127.0.0.1" } } }""")]
    [InlineData("""{ "ConnectionStrings": { "opsmind": [] } }""")]
    public void Unusable_setting_never_opens_the_demo(string json)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        var configuration = new ConfigurationBuilder().AddJsonStream(stream).Build();

        Assert.Throws<InvalidOperationException>(() => Accounts.FindConnectionString(configuration));
    }

    [Theory]
    [InlineData("192.0.2.7", "192.0.2.7")]
    [InlineData("::ffff:192.0.2.7", "192.0.2.7")]
    [InlineData("2001:db8:1:2:aaaa:bbbb:cccc:dddd", "2001:db8:1:2::")]
    public void Rate_limit_counts_an_ipv6_network_as_one_client(string address, string expected) =>
        Assert.Equal(IPAddress.Parse(expected), ApiHost.NetworkOf(IPAddress.Parse(address)));

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void Accounts_need_a_directory_for_the_keys_outside_development(string environment)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => Build("--ConnectionStrings:OpsMind", ValidConnection, "--environment", environment));

        Assert.Contains("DataProtection:KeysDirectory", exception.Message);
    }

    [Fact]
    public void Accounts_start_without_the_directory_in_development() =>
        Build("--ConnectionStrings:OpsMind", ValidConnection, "--environment", "Development");

    private static void Build(params string[] args) => ApiHost.Build(["--contentRoot", AppContext.BaseDirectory, .. args]);
}

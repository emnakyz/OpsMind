using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpsMind.BuildingBlocks;

namespace OpsMind.Modules.AiOrchestration.Tests;

public sealed class ConfigurationTests
{
    private const string Local = "http://127.0.0.1:11434/v1";

    [Fact]
    public void Without_a_model_there_is_no_explainer()
    {
        var services = new ServiceCollection();

        Assert.Equal((false, false), services.AddAiOrchestrationModule(Configuration()));
        Assert.Empty(services);
    }

    [Theory]
    [InlineData(Local, "false")]
    [InlineData("http://localhost:11434/v1", "false")]
    [InlineData("http://[::1]:11434/v1", "false")]
    [InlineData("https://api.example.com/v1", "true")]
    public void Model_on_this_computer_or_an_accepted_remote_one_is_used(string endpoint, string allowRemote)
    {
        var services = new ServiceCollection();

        Assert.Equal((true, false), services.AddAiOrchestrationModule(Configuration(("Ai:Endpoint", endpoint), ("Ai:Model", "m"), ("Ai:AllowRemote", allowRemote))));
        Assert.NotNull(services.BuildServiceProvider().GetRequiredService<IExplainer>());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("m")]
    public void Model_for_embeddings_needs_no_other_one(string? model)
    {
        var services = new ServiceCollection();

        Assert.Equal((model is not null, true), services.AddAiOrchestrationModule(Configuration(("Ai:Endpoint", Local), ("Ai:Model", model), ("Ai:EmbeddingModel", "e"))));
        var provider = services.BuildServiceProvider();
        Assert.Equal("e", provider.GetRequiredService<IEmbedder>().Model);
        Assert.Equal(model is not null, provider.GetService<IExplainer>() is not null);
    }

    // A remote model receives incident data and can cost money.
    [Theory]
    [InlineData("https://api.example.com/v1")]
    [InlineData("http://127.0.0.1.example.com/v1")]
    [InlineData("http://192.0.2.1/v1")]
    [InlineData("http://192.0.2.1/v1", "Ai:EmbeddingModel")]
    public void Remote_model_must_be_accepted_explicitly(string endpoint, string setting = "Ai:Model")
    {
        var exception = Assert.Throws<InvalidOperationException>(() =>
            new ServiceCollection().AddAiOrchestrationModule(Configuration(("Ai:Endpoint", endpoint), (setting, "m"), ("Ai:ApiKey", "secret-value"))));

        Assert.Contains("Ai:AllowRemote", exception.Message);
        Assert.DoesNotContain("secret-value", exception.ToString());
    }

    [Theory]
    [InlineData(Local, null)]
    [InlineData(null, "m")]
    [InlineData("not an address", "m")]
    [InlineData("file:///etc/passwd", "m")]
    public void Incomplete_configuration_stops_the_start(string? endpoint, string? model)
    {
        foreach (var setting in new[] { "Ai:Model", "Ai:EmbeddingModel" })
        {
            Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddAiOrchestrationModule(Configuration(("Ai:Endpoint", endpoint), (setting, model))));
        }
    }

    // HTTP_PROXY is common in companies. Evidence for a model on this computer must not leave through it.
    [Fact]
    public async Task Local_model_is_never_asked_through_a_proxy()
    {
        using var proxy = new TcpListener(IPAddress.Loopback, 0);
        proxy.Start();
        var before = HttpClient.DefaultProxy;
        HttpClient.DefaultProxy = new EverythingThrough(new Uri($"http://{proxy.LocalEndpoint}"));
        try
        {
            var services = new ServiceCollection();
            services.AddAiOrchestrationModule(Configuration(("Ai:Endpoint", "http://127.0.0.1:1/v1"), ("Ai:Model", "m"), ("Ai:EmbeddingModel", "e")));
            var provider = services.BuildServiceProvider();
            var explainer = provider.GetRequiredService<IExplainer>();

            await Assert.ThrowsAsync<ModelUnavailableException>(() =>
                explainer.ExplainAsync(new Brief("14:00 UTC", [], [], [], []), null, Language.English, TestContext.Current.CancellationToken));
            await Assert.ThrowsAsync<ModelUnavailableException>(() =>
                provider.GetRequiredService<IEmbedder>().EmbedAsync(["text"], 3, TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));

            Assert.False(proxy.Pending(), "The proxy was asked.");
        }
        finally
        {
            HttpClient.DefaultProxy = before;
        }
    }

    private sealed class EverythingThrough(Uri proxy) : IWebProxy
    {
        public ICredentials? Credentials { get; set; }

        public Uri GetProxy(Uri destination) => proxy;

        public bool IsBypassed(Uri host) => false;
    }

    private static IConfiguration Configuration(params (string Key, string? Value)[] settings) =>
        new ConfigurationBuilder().AddInMemoryCollection(settings.ToDictionary(setting => setting.Key, setting => setting.Value)).Build();
}

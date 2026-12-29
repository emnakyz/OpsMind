using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace OpsMind.Modules.AiOrchestration.Tests;

public sealed class ConfigurationTests
{
    private const string Local = "http://127.0.0.1:11434/v1";

    [Fact]
    public void Without_a_model_there_is_no_explainer()
    {
        var services = new ServiceCollection();

        Assert.False(services.AddAiOrchestrationModule(Configuration()));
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

        Assert.True(services.AddAiOrchestrationModule(Configuration(("Ai:Endpoint", endpoint), ("Ai:Model", "m"), ("Ai:AllowRemote", allowRemote))));
        Assert.NotNull(services.BuildServiceProvider().GetRequiredService<IExplainer>());
    }

    // A remote model receives incident data and can cost money.
    [Theory]
    [InlineData("https://api.example.com/v1")]
    [InlineData("http://127.0.0.1.example.com/v1")]
    [InlineData("http://192.0.2.1/v1")]
    public void Remote_model_must_be_accepted_explicitly(string endpoint)
    {
        var exception = Assert.Throws<InvalidOperationException>(() =>
            new ServiceCollection().AddAiOrchestrationModule(Configuration(("Ai:Endpoint", endpoint), ("Ai:Model", "m"), ("Ai:ApiKey", "secret-value"))));

        Assert.Contains("Ai:AllowRemote", exception.Message);
        Assert.DoesNotContain("secret-value", exception.ToString());
    }

    [Theory]
    [InlineData(Local, null)]
    [InlineData(null, "m")]
    [InlineData("not an address", "m")]
    [InlineData("file:///etc/passwd", "m")]
    public void Incomplete_configuration_stops_the_start(string? endpoint, string? model) =>
        Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddAiOrchestrationModule(Configuration(("Ai:Endpoint", endpoint), ("Ai:Model", model))));

    private static IConfiguration Configuration(params (string Key, string? Value)[] settings) =>
        new ConfigurationBuilder().AddInMemoryCollection(settings.ToDictionary(setting => setting.Key, setting => setting.Value)).Build();
}

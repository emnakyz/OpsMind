using System.ClientModel;
using System.ClientModel.Primitives;
using System.Net;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenAI;

namespace OpsMind.Modules.AiOrchestration;

public static class AiOrchestrationModule
{
    /// <summary>Adds the explainer when a model is configured. Without <c>Ai:Endpoint</c> and <c>Ai:Model</c> it adds nothing and returns false.</summary>
    /// <exception cref="InvalidOperationException">The configuration is incomplete, or it names another computer without <c>Ai:AllowRemote</c>.</exception>
    public static bool AddAiOrchestrationModule(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection("Ai");
        var (address, model) = (section["Endpoint"], section["Model"]);
        if (string.IsNullOrWhiteSpace(address) && string.IsNullOrWhiteSpace(model))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(model) || !Uri.TryCreate(address, UriKind.Absolute, out var endpoint) || endpoint.Scheme is not ("http" or "https"))
        {
            throw new InvalidOperationException("A language model needs both Ai:Endpoint, an http or https address, and Ai:Model.");
        }

        // Another computer receives tenant data and may charge for it, so that is never the result of a wrong address alone.
        var local = endpoint.IsLoopback && (endpoint.HostNameType == UriHostNameType.Dns || IPAddress.IsLoopback(IPAddress.Parse(endpoint.Host.Trim('[', ']'))));
        if (!local && !section.GetValue<bool>("AllowRemote"))
        {
            throw new InvalidOperationException("Ai:Endpoint is not on this computer. It would receive incident data and may cost money. Set Ai:AllowRemote to true to accept that.");
        }

        var client = new OpenAIClient(
            // Local servers ignore the key, but the client insists on one.
            new ApiKeyCredential(section["ApiKey"] is { Length: > 0 } key ? key : "local"),
            new OpenAIClientOptions
            {
                Endpoint = endpoint,
                NetworkTimeout = Timeout.InfiniteTimeSpan, // The explainer has the time limit.
                RetryPolicy = new ClientRetryPolicy(maxRetries: 0),
                // A proxy from the environment would carry a request for this computer to another one.
                Transport = new HttpClientPipelineTransport(new HttpClient(new SocketsHttpHandler { UseProxy = !local, AllowAutoRedirect = false })
                {
                    Timeout = Timeout.InfiniteTimeSpan,
                }),
            });

        services.AddSingleton<IChatClient>(client.GetChatClient(model).AsIChatClient());
        services.AddSingleton<IExplainer, Explainer>();
        return true;
    }
}

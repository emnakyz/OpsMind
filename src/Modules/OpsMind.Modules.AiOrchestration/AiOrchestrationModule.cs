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
    /// <summary>
    /// Adds <see cref="IExplainer"/>, <see cref="IAnswerer"/>, <see cref="ITriager"/> and <see cref="IPlanner"/> when <c>Ai:Model</c> is configured and <see cref="IEmbedder"/> when <c>Ai:EmbeddingModel</c> is, both at <c>Ai:Endpoint</c>.
    /// Without any of the three it adds nothing.
    /// </summary>
    /// <returns>Which of the two models were added. The one that explains also answers.</returns>
    /// <exception cref="InvalidOperationException">The configuration is incomplete, or it names another computer without <c>Ai:AllowRemote</c>.</exception>
    public static (bool Explainer, bool Embedder) AddAiOrchestrationModule(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection("Ai");
        var (address, model, embeddingModel) = (section["Endpoint"], section["Model"], section["EmbeddingModel"]);
        var (explainer, embedder) = (!string.IsNullOrWhiteSpace(model), !string.IsNullOrWhiteSpace(embeddingModel));
        if (string.IsNullOrWhiteSpace(address) && !explainer && !embedder)
        {
            return (false, false);
        }

        if (!(explainer || embedder) || !Uri.TryCreate(address, UriKind.Absolute, out var endpoint) || endpoint.Scheme is not ("http" or "https"))
        {
            throw new InvalidOperationException("A language model needs Ai:Endpoint, an http or https address, and at least one of Ai:Model and Ai:EmbeddingModel.");
        }

        // Another computer receives tenant data and may charge for it, so that is never the result of a wrong address alone.
        var local = endpoint.IsLoopback && (endpoint.HostNameType == UriHostNameType.Dns || IPAddress.IsLoopback(IPAddress.Parse(endpoint.Host.Trim('[', ']'))));
        if (!local && !section.GetValue<bool>("AllowRemote"))
        {
            throw new InvalidOperationException("Ai:Endpoint is not on this computer. It would receive incident data or documents and may cost money. Set Ai:AllowRemote to true to accept that.");
        }

        var client = new OpenAIClient(
            // Local servers ignore the key, but the client insists on one.
            new ApiKeyCredential(section["ApiKey"] is { Length: > 0 } key ? key : "local"),
            new OpenAIClientOptions
            {
                Endpoint = endpoint,
                NetworkTimeout = Timeout.InfiniteTimeSpan, // The queue and the embedder have the time limits.
                RetryPolicy = new ClientRetryPolicy(maxRetries: 0),
                // A proxy from the environment would carry a request for this computer to another one.
                Transport = new HttpClientPipelineTransport(new HttpClient(new BoundedHandler(new SocketsHttpHandler { UseProxy = !local, AllowAutoRedirect = false }))
                {
                    Timeout = Timeout.InfiniteTimeSpan,
                }),
            });

        if (explainer)
        {
            services.AddSingleton<IChatClient>(client.GetChatClient(model).AsIChatClient());
            services.AddSingleton<ModelQueue>();
            services.AddSingleton<IExplainer, Explainer>();
            services.AddSingleton<IAnswerer, Answerer>();
            services.AddSingleton<ITriager, Triager>();
            services.AddSingleton<IPlanner, Planner>();
        }

        if (embedder)
        {
            services.AddSingleton<IEmbedder>(new Embedder(client.GetEmbeddingClient(embeddingModel).AsIEmbeddingGenerator(), embeddingModel!));
        }

        return (explainer, embedder);
    }

    // The client would read an answer of any length into memory.
    private sealed class BoundedHandler(HttpMessageHandler inner) : DelegatingHandler(inner)
    {
        // Far above 16 vectors written as numbers, the longest answer there is.
        private const long MaxResponseBytes = 4 * 1024 * 1024;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = await base.SendAsync(request, cancellationToken);
            try
            {
                await response.Content.LoadIntoBufferAsync(MaxResponseBytes, cancellationToken);
                return response;
            }
            catch
            {
                response.Dispose();
                throw;
            }
        }
    }
}

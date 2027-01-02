using OpsMind.Modules.AiOrchestration;
using OpsMind.Modules.Documents;

namespace OpsMind.Api;

/// <summary>Connects the Documents module with the model of the AiOrchestration module, because modules never reference each other.</summary>
internal sealed class DocumentEmbedder(IEmbedder embedder, ILogger<DocumentEmbedder> logger) : ITextEmbedder
{
    private volatile bool _wasAvailable = true;

    public string Model => embedder.Model;

    /// <summary>Adds the configured models and connects them.</summary>
    /// <returns>Whether there is a model that explains and answers.</returns>
    public static bool AddModels(IServiceCollection services, IConfiguration configuration)
    {
        var (hasExplainer, hasEmbedder) = services.AddAiOrchestrationModule(configuration);
        if (hasEmbedder)
        {
            services.AddSingleton<ITextEmbedder, DocumentEmbedder>();
        }

        return hasExplainer;
    }

    public async Task<IReadOnlyList<float[]>?> EmbedAsync(IReadOnlyList<string> texts, TimeSpan timeout, CancellationToken cancellationToken)
    {
        try
        {
            var vectors = await embedder.EmbedAsync(texts, DocumentsModule.EmbeddingDimensions, timeout, cancellationToken);
            _wasAvailable = true;
            return vectors;
        }
        catch (ModelUnavailableException exception)
        {
            // Once per failure of the model, not per search or attempt. The type only: messages can repeat what was sent.
            if (_wasAvailable)
            {
                logger.LogWarning("The embedding model is not available: {Cause}", exception.InnerException?.GetType().Name);
            }

            _wasAvailable = false;
            return null;
        }
    }
}

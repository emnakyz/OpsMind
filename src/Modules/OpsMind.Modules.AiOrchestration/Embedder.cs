using Microsoft.Extensions.AI;

namespace OpsMind.Modules.AiOrchestration;

internal sealed class Embedder(IEmbeddingGenerator<string, Embedding<float>> generator, string model) : IEmbedder
{
    public string Model => model;

    public async Task<IReadOnlyList<float[]>> EmbedAsync(IReadOnlyList<string> texts, int dimensions, TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(timeout);
        try
        {
            var embeddings = await generator.GenerateAsync(texts, cancellationToken: limit.Token);
            return embeddings.Count == texts.Count
                ? [.. embeddings.Select(embedding => Normalize(embedding.Vector.Span, dimensions))]
                : throw new InvalidDataException("The model returned another number of vectors than texts.");
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ModelUnavailableException(exception);
        }
    }

    // Length 1 also keeps every number inside the range of the half precision in which vectors are stored.
    private static float[] Normalize(ReadOnlySpan<float> vector, int dimensions)
    {
        var sum = 0.0;
        foreach (var number in vector)
        {
            sum += (double)number * number;
        }

        // Not finite as soon as one number is not.
        if (vector.Length != dimensions || !double.IsFinite(sum) || sum == 0)
        {
            throw new InvalidDataException("The model returned an unusable vector.");
        }

        var length = Math.Sqrt(sum);
        var normalized = new float[vector.Length];
        for (var i = 0; i < normalized.Length; i++)
        {
            normalized[i] = (float)(vector[i] / length);
        }

        return normalized;
    }
}

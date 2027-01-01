namespace OpsMind.Modules.Documents;

/// <summary>What the module needs from a model. The host supplies it, or nothing: then documents are found by words only.</summary>
public interface ITextEmbedder
{
    /// <summary>Stored with every vector, because vectors of different models cannot be compared.</summary>
    string Model { get; }

    /// <returns>One vector per text with <see cref="DocumentsModule.EmbeddingDimensions"/> numbers between -1 and 1, in the same order. Null when the model is not available in time.</returns>
    Task<IReadOnlyList<float[]>?> EmbedAsync(IReadOnlyList<string> texts, TimeSpan timeout, CancellationToken cancellationToken);
}

namespace OpsMind.Modules.AiOrchestration;

/// <summary>Turns texts into vectors whose directions are close when the meanings are (ADR 0010).</summary>
public interface IEmbedder
{
    /// <summary>The configured model. Vectors of different models cannot be compared.</summary>
    string Model { get; }

    /// <param name="texts">At least one text.</param>
    /// <param name="dimensions">How many numbers each vector must have.</param>
    /// <param name="timeout">Ends the request like an unreachable model.</param>
    /// <param name="cancellationToken">Ends the request on behalf of the caller.</param>
    /// <returns>One vector of length 1 per text, in the same order.</returns>
    /// <exception cref="ModelUnavailableException">The model cannot be reached, did not answer in time or answered with something else than usable vectors.</exception>
    Task<IReadOnlyList<float[]>> EmbedAsync(IReadOnlyList<string> texts, int dimensions, TimeSpan timeout, CancellationToken cancellationToken);
}

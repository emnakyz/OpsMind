using System.Text.Json;
using Microsoft.Extensions.AI;

namespace OpsMind.Modules.AiOrchestration;

/// <summary>The one way to the language model. Everything that asks it waits in the same queue and has its answers checked.</summary>
internal sealed class ModelQueue(IChatClient model)
{
    public const int Attempts = 2;
    public const int MaxAnswerTokens = 700;

    // shortcut: what eng/ollama.ps1 gives the model, make it a setting when a model with less is used. A server may cut longer requests without saying so.
    public const int ContextTokens = 8_192;

    private const int MaxRunningAndWaiting = 3;

    // Loading a model from a slow disk takes minutes; an answer after that takes seconds.
    private static readonly TimeSpan _timeout = TimeSpan.FromMinutes(6);

    // shortcut: per process, use a shared limit when there is more than one instance. The model answers one question at a time.
    private readonly SemaphoreSlim _turn = new(1, 1);
    private int _runningAndWaiting;

    public static ChatOptions Options(string name, string schema) => new()
    {
        Temperature = 0,
        MaxOutputTokens = MaxAnswerTokens,
        Reasoning = new ReasoningOptions { Effort = ReasoningEffort.None },
        ResponseFormat = ChatResponseFormat.ForJsonSchema(JsonDocument.Parse(schema).RootElement.Clone(), name),
    };

    /// <param name="options">How to answer.</param>
    /// <param name="instructions">The rules for the model.</param>
    /// <param name="request">What was given and the question.</param>
    /// <param name="check">Reads an answer. Null when it must not be shown.</param>
    /// <param name="objection">What the model is told before its last attempt.</param>
    /// <param name="cancellationToken">Ends the waiting and the request.</param>
    /// <returns>Null when no attempt passed the check.</returns>
    public async Task<T?> AskAsync<T>(
        ChatOptions options, string instructions, string request, Func<string, T?> check, string objection, CancellationToken cancellationToken)
        where T : class
    {
        try
        {
            if (Interlocked.Increment(ref _runningAndWaiting) > MaxRunningAndWaiting)
            {
                throw new ModelBusyException();
            }

            await _turn.WaitAsync(cancellationToken);
            try
            {
                List<ChatMessage> messages = [new(ChatRole.System, instructions), new(ChatRole.User, request)];
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeout.CancelAfter(_timeout);

                for (var attempt = 0; attempt < Attempts; attempt++)
                {
                    var answer = await AnswerAsync(messages, options, timeout.Token, cancellationToken);
                    if (check(answer) is { } accepted)
                    {
                        return accepted;
                    }

                    messages.Add(new(ChatRole.Assistant, answer));
                    messages.Add(new(ChatRole.User, objection));
                }

                return null;
            }
            finally
            {
                _turn.Release();
            }
        }
        finally
        {
            Interlocked.Decrement(ref _runningAndWaiting);
        }
    }

    private async Task<string> AnswerAsync(List<ChatMessage> messages, ChatOptions options, CancellationToken timeout, CancellationToken caller)
    {
        try
        {
            return (await model.GetResponseAsync(messages, options, timeout)).Text;
        }
        catch (Exception exception) when (!caller.IsCancellationRequested)
        {
            throw new ModelUnavailableException(exception);
        }
    }
}

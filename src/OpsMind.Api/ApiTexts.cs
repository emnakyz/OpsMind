using OpsMind.BuildingBlocks;

namespace OpsMind.Api;

/// <summary>Keys of the texts that the host itself shows to users.</summary>
internal static class ApiTexts
{
    public const string InvalidMoment = "analysis.invalid-moment";
    public const string InvalidQuestion = "explanation.invalid-question";
    public const string ModelBusy = "explanation.model-busy";
    public const string ModelUnavailable = "explanation.model-unavailable";
    public const string SignInFailed = "session.sign-in-failed";

    public static IReadOnlyDictionary<Language, Texts> Load() =>
        Texts.LoadAll(typeof(ApiTexts).Assembly, new HashSet<string> { InvalidMoment, InvalidQuestion, ModelBusy, ModelUnavailable, SignInFailed });
}

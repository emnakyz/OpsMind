using OpsMind.BuildingBlocks;

namespace OpsMind.Api;

/// <summary>Keys of the texts that the host itself shows to users.</summary>
internal static class ApiTexts
{
    public const string AnswerModelUnavailable = "answer.model-unavailable";
    public const string DocumentInvalidName = "document.invalid-name";
    public const string DocumentQuotaExceeded = "document.quota-exceeded";
    public const string DocumentTooLarge = "document.too-large";
    public const string DocumentTooManyUploads = "document.too-many-uploads";
    public const string DocumentTooSlow = "document.too-slow";
    public const string DocumentUnsupportedType = "document.unsupported-type";
    public const string InvalidMoment = "analysis.invalid-moment";
    public const string InvalidQuestion = "explanation.invalid-question";
    public const string ModelBusy = "explanation.model-busy";
    public const string ModelUnavailable = "explanation.model-unavailable";
    public const string RequestDecided = "request.decided";
    public const string RequestInvalid = "request.invalid";
    public const string RequestInvalidDecision = "request.invalid-decision";
    public const string RequestModelUnavailable = "request.model-unavailable";
    public const string RequestQuotaExceeded = "request.quota-exceeded";
    public const string SearchBusy = "search.busy";
    public const string SearchInvalidQuery = "search.invalid-query";
    public const string SearchTooSlow = "search.too-slow";
    public const string SignInFailed = "session.sign-in-failed";

    public static IReadOnlyDictionary<Language, Texts> Load() =>
        Texts.LoadAll(typeof(ApiTexts).Assembly, new HashSet<string>
        {
            AnswerModelUnavailable, DocumentInvalidName, DocumentQuotaExceeded, DocumentTooLarge, DocumentTooManyUploads, DocumentTooSlow, DocumentUnsupportedType,
            InvalidMoment, InvalidQuestion, ModelBusy, ModelUnavailable, RequestDecided, RequestInvalid, RequestInvalidDecision, RequestModelUnavailable, RequestQuotaExceeded,
            SearchBusy, SearchInvalidQuery, SearchTooSlow, SignInFailed,
        });
}

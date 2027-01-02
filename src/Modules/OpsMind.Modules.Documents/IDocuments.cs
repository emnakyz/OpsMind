using System.Text.Json.Serialization;
using OpsMind.BuildingBlocks;

namespace OpsMind.Modules.Documents;

/// <param name="Failure">Set only when the status is <see cref="DocumentStatus.Failed"/>.</param>
/// <param name="Language">The code of the detected language, or null when it is not known.</param>
/// <param name="Sections">How many sections the text has. Zero until the document is ready.</param>
/// <param name="UploaderId">Null for documents from before it was recorded.</param>
public sealed record DocumentInfo(
    Guid Id,
    string Name,
    DocumentKind Kind,
    long SizeBytes,
    DocumentStatus Status,
    DocumentFailure? Failure,
    string? Language,
    int Sections,
    DateTimeOffset UploadedAtUtc,
    [property: JsonIgnore] Guid? UploaderId)
{
    /// <summary>The name of the uploader. Filled by the host, because this module knows no accounts.</summary>
    public string? UploadedBy { get; init; }
}

[JsonConverter(typeof(JsonStringEnumConverter<DocumentKind>))]
public enum DocumentKind
{
    Pdf,
    Docx,
    Markdown,
    Text,
}

[JsonConverter(typeof(JsonStringEnumConverter<DocumentStatus>))]
public enum DocumentStatus
{
    Pending,
    Processing,
    Ready,
    Failed,
}

[JsonConverter(typeof(JsonStringEnumConverter<DocumentFailure>))]
public enum DocumentFailure
{
    /// <summary>Damaged, protected with a password, or not what its name says.</summary>
    Unreadable,

    /// <summary>Nothing to read, for example scanned pages.</summary>
    NoText,

    /// <summary>Above a limit of ADR 0009.</summary>
    TooLong,

    TimedOut,

    /// <summary>The worker died every time it processed the document.</summary>
    Crashed,

    /// <summary>The documents of the tenant have too much text together.</summary>
    QuotaExceeded,
}

/// <param name="Text">Untrusted text of the document, including its heading.</param>
public sealed record DocumentSection(int Number, SectionPlace Place, string Text);

/// <summary>Where a reader finds the section again: a page, a heading, or a range of lines.</summary>
/// <param name="Heading">Empty for the text before the first heading.</param>
public sealed record SectionPlace(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Page = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Heading = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? FromLine = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? ToLine = null);

public enum UploadOutcome
{
    Created,
    Exists,
    InvalidName,
    UnsupportedType,
    QuotaExceeded,
}

/// <param name="Document">Set when the document was created or exists already.</param>
public sealed record UploadResult(UploadOutcome Outcome, DocumentInfo? Document = null);

/// <summary>The documents of one tenant. A document of another tenant is treated like one that does not exist.</summary>
public interface IDocuments
{
    /// <summary>Newest first.</summary>
    Task<IReadOnlyList<DocumentInfo>> ListAsync(TenantId tenant, CancellationToken cancellationToken);

    /// <summary>Stores a file of at most <see cref="DocumentsModule.MaxFileBytes"/> for the worker. The same content is stored once per tenant.</summary>
    /// <param name="tenant">The owner of the document.</param>
    /// <param name="uploader">The signed-in user, kept with a new document. Null when unknown.</param>
    /// <param name="name">The name of the file.</param>
    /// <param name="content">The file.</param>
    /// <param name="cancellationToken">Ends the upload.</param>
    Task<UploadResult> UploadAsync(TenantId tenant, Guid? uploader, string name, byte[] content, CancellationToken cancellationToken);

    /// <summary>The text in reading order, empty until the document is ready. Null when there is no such document.</summary>
    Task<IReadOnlyList<DocumentSection>?> GetSectionsAsync(TenantId tenant, Guid id, CancellationToken cancellationToken);

    /// <summary>Removes the file and its text. False when there is no such document.</summary>
    Task<bool> DeleteAsync(TenantId tenant, Guid id, CancellationToken cancellationToken);
}

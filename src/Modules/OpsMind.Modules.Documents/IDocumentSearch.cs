using System.Text.Json.Serialization;
using OpsMind.BuildingBlocks;

namespace OpsMind.Modules.Documents;

/// <summary>Finds places in the documents of one tenant by words and by meaning (ADR 0010).</summary>
public interface IDocumentSearch
{
    /// <summary>The best match comes first. At most 10 places, and at most 3 of the same document.</summary>
    /// <param name="tenant">The only tenant whose documents are searched.</param>
    /// <param name="query">A question or words, as typed. One of its words is enough for a match.</param>
    /// <param name="cancellationToken">Ends the search.</param>
    /// <returns>Null when the database takes too long.</returns>
    Task<SearchResult?> SearchAsync(TenantId tenant, string query, CancellationToken cancellationToken);
}

/// <param name="MeaningSearched">False when there is no model or it did not answer in time. Then only words were searched.</param>
public sealed record SearchResult(bool MeaningSearched, IReadOnlyList<SearchHit> Results);

/// <param name="Text">Untrusted text of the document: a section or a part of it.</param>
/// <param name="UploaderId">Null for documents from before it was recorded.</param>
/// <param name="SectionNumber">The <see cref="DocumentSection.Number"/> of the section, because two sections can have the same place.</param>
public sealed record SearchHit(
    Guid DocumentId,
    string DocumentName,
    SectionPlace Place,
    string Text,
    IReadOnlyList<SearchMatch> MatchedBy,
    DateTimeOffset UploadedAtUtc,
    [property: JsonIgnore] Guid? UploaderId,
    [property: JsonIgnore] int SectionNumber)
{
    /// <summary>The name of the uploader, because two documents can have the same name. Filled by the host, because this module knows no accounts.</summary>
    public string? UploadedBy { get; init; }
}

[JsonConverter(typeof(JsonStringEnumConverter<SearchMatch>))]
public enum SearchMatch
{
    Words,
    Meaning,
}

using System.Globalization;
using System.Linq.Expressions;
using System.Security.Cryptography;
using System.Text;
using System.Text.Unicode;
using Microsoft.EntityFrameworkCore;
using OpsMind.BuildingBlocks;
using OpsMind.Modules.Documents.Parsing;

namespace OpsMind.Modules.Documents;

internal sealed class DocumentStore(DocumentsDbContext database) : IDocuments
{
    public const int MaxNameLength = 255;

    private const int MaxDocumentsPerTenant = 500;
    private const long MaxBytesPerTenant = 1024L * 1024 * 1024;

    private static readonly Expression<Func<DocumentRecord, DocumentInfo>> _toInfo = document => new DocumentInfo(
        document.Id, document.Name, document.Kind, document.SizeBytes, document.Status, document.Failure, document.Language, document.SectionCount, document.UploadedAtUtc,
        document.UploadedBy);

    public async Task<IReadOnlyList<DocumentInfo>> ListAsync(TenantId tenant, CancellationToken cancellationToken) =>
        await OfTenant(tenant).OrderByDescending(document => document.UploadedAtUtc).ThenBy(document => document.Id).Select(_toInfo).ToListAsync(cancellationToken);

    public async Task<UploadResult> UploadAsync(TenantId tenant, Guid? uploader, string name, byte[] content, CancellationToken cancellationToken)
    {
        if (FindUsableName(name) is not { } usableName)
        {
            return new UploadResult(UploadOutcome.InvalidName);
        }

        if (FindKind(usableName, content) is not { } kind)
        {
            return new UploadResult(UploadOutcome.UnsupportedType);
        }

        var hash = SHA256.HashData(content);
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);

        // One upload per tenant at a time, so that parallel ones can neither exceed the quota nor store the same file twice.
        await database.LockTenantAsync(tenant.Value, cancellationToken);

        if (await OfTenant(tenant).Where(document => document.Hash == hash).Select(_toInfo).SingleOrDefaultAsync(cancellationToken) is { } existing)
        {
            return new UploadResult(UploadOutcome.Exists, existing);
        }

        if (await OfTenant(tenant).CountAsync(cancellationToken) >= MaxDocumentsPerTenant
            || await OfTenant(tenant).SumAsync(document => document.SizeBytes, cancellationToken) + content.Length > MaxBytesPerTenant)
        {
            return new UploadResult(UploadOutcome.QuotaExceeded);
        }

        var document = new DocumentRecord
        {
            Id = Guid.NewGuid(), TenantId = tenant.Value, UploadedBy = uploader, Name = usableName, Kind = kind, SizeBytes = content.Length, Hash = hash,
        };
        database.Files.Add(new FileRecord { Document = document, Content = content });
        await database.SaveChangesAsync(cancellationToken);
        var created = await OfTenant(tenant).Where(stored => stored.Id == document.Id).Select(_toInfo).SingleAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new UploadResult(UploadOutcome.Created, created);
    }

    public async Task<IReadOnlyList<DocumentSection>?> GetSectionsAsync(TenantId tenant, Guid id, CancellationToken cancellationToken)
    {
        if (!await OfTenant(tenant).AnyAsync(document => document.Id == id, cancellationToken))
        {
            return null;
        }

        return await database.Sections
            .Where(section => section.DocumentId == id && section.Document!.TenantId == tenant.Value)
            .OrderBy(section => section.Number)
            .Select(section => new DocumentSection(section.Number, new SectionPlace(section.Page, section.Heading, section.FromLine, section.ToLine), section.Text))
            .ToListAsync(cancellationToken);
    }

    // The file and the sections go with the document (ON DELETE CASCADE).
    public async Task<bool> DeleteAsync(TenantId tenant, Guid id, CancellationToken cancellationToken) =>
        await OfTenant(tenant).Where(document => document.Id == id).ExecuteDeleteAsync(cancellationToken) > 0;

    private IQueryable<DocumentRecord> OfTenant(TenantId tenant) => database.Documents.Where(document => document.TenantId == tenant.Value);

    // Invisible characters could make a name look like another one. Composed, because macOS sends "ş" as two characters.
    private static string? FindUsableName(string name)
    {
        if (name.EnumerateRunes().Any(rune => rune.Value is '/' or '\\' || (rune.Value & 0xFFFE) == 0xFFFE
            || Rune.GetUnicodeCategory(rune) is UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator))
        {
            return null;
        }

        name = PlainText.Clean(name).Trim();
        return name.Length is > 0 and <= MaxNameLength ? name : null;
    }

    // The name says what the user means, the content has to agree. Whether the file is intact is for the worker to find out.
    private static DocumentKind? FindKind(string name, ReadOnlySpan<byte> content)
    {
        DocumentKind? kind = Path.GetExtension(name).ToLowerInvariant() switch
        {
            ".pdf" => DocumentKind.Pdf,
            ".docx" => DocumentKind.Docx,
            ".md" or ".markdown" => DocumentKind.Markdown,
            ".txt" or ".log" => DocumentKind.Text,
            _ => null,
        };
        var isZip = content.StartsWith("PK\u0003\u0004"u8);

        return kind switch
        {
            null => null,
            // Readers accept a few bytes before the signature, and some scanners write them.
            DocumentKind.Pdf => content[..Math.Min(content.Length, 1024)].IndexOf("%PDF-"u8) >= 0 ? kind : null,
            DocumentKind.Docx => isZip ? kind : null,
            _ => !isZip && !content.StartsWith("%PDF-"u8) && Utf8.IsValid(content) ? kind : null,
        };
    }
}

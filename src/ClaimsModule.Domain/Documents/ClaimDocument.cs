using System.Collections.Frozen;
using System.Globalization;
using System.Text;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Claims.Events;
using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Shared;

namespace ClaimsModule.Domain.Documents;

public enum DocumentType
{
    PoliceReport,
    MedicalReport,
    Invoice,
    Other,
}

public sealed record ClaimDocumentUploaded(
    Guid ClaimId,
    Guid OrganisationId,
    Guid? ActorUserId,
    DateTimeOffset OccurredAt,
    Guid DocumentId,
    string DocumentName,
    DocumentType DocumentType,
    long FileSizeBytes) : ClaimDomainEvent(ClaimId, OrganisationId, ActorUserId, OccurredAt);

public static class DocumentRules
{
    public const long MaxFileSizeBytes = 50L * 1024 * 1024;
    public const int MaxFileNameLength = 255;
    public const int MaxNotesLength = 500;
    public const int MaxStorageProviderLength = 50;

    public static FrozenSet<string> AllowedContentTypes { get; } = new[]
    {
        "application/pdf",
        "image/jpeg",
        "image/png",
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        "text/plain",
        "text/csv",
    }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);
}

public static class FileNameSanitizer
{
    private static readonly FrozenSet<char> Forbidden = "<>:\"/\\|?*".ToFrozenSet();

    public static string Sanitize(string? fileName)
    {
        var name = (fileName ?? string.Empty).Replace('\\', '/');
        name = name[(name.LastIndexOf('/') + 1)..];

        var builder = new StringBuilder(name.Length);
        foreach (var c in name.Normalize(NormalizationForm.FormC))
        {
            if (!char.IsControl(c) && !Forbidden.Contains(c))
            {
                builder.Append(c);
            }
        }

        var sanitized = builder.ToString().Replace("..", ".", StringComparison.Ordinal).Trim().TrimStart('.').Trim();
        if (sanitized.Length > DocumentRules.MaxFileNameLength)
        {
            var extension = Path.GetExtension(sanitized);
            sanitized = sanitized[..(DocumentRules.MaxFileNameLength - extension.Length)] + extension;
        }

        return sanitized.Length == 0 ? "document" : sanitized;
    }
}

public sealed class ClaimDocument : AggregateRoot
{
    private ClaimDocument()
    {
    }

    private ClaimDocument(Guid id)
        : base(id)
    {
    }

    public Guid ClaimId { get; private set; }

    public Guid OrganisationId { get; private set; }

    public DocumentType DocumentType { get; private set; }

    public string DocumentName { get; private set; } = string.Empty;

    public string BlobPath { get; private set; } = string.Empty;

    // The storage the bytes were written to (e.g. "LocalFileSystem", "AzureBlob"). Opaque to the domain: reads must go
    // to this storage even after the configured write provider changes.
    public string StorageProvider { get; private set; } = string.Empty;

    public string ContentType { get; private set; } = string.Empty;

    public long FileSizeBytes { get; private set; }

    public DateTimeOffset UploadedAt { get; private set; }

    public Guid UploadedByUserId { get; private set; }

    public string? Notes { get; private set; }

    public static ClaimDocument Upload(
        Claim claim,
        DocumentType documentType,
        string? fileName,
        string? contentType,
        long fileSizeBytes,
        string? notes,
        string storageProvider,
        Actor uploadedBy,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(claim);
        ArgumentNullException.ThrowIfNull(uploadedBy);
        ArgumentException.ThrowIfNullOrWhiteSpace(storageProvider);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(storageProvider.Length, DocumentRules.MaxStorageProviderLength, nameof(storageProvider));

        var errors = new List<DomainError>();
        if (!Enum.IsDefined(documentType))
        {
            errors.Add(new DomainError("DOCUMENT_TYPE", "DocumentType", "Invalid document type."));
        }

        if (string.IsNullOrWhiteSpace(contentType) || !DocumentRules.AllowedContentTypes.Contains(contentType))
        {
            errors.Add(new DomainError("DOCUMENT_CONTENT_TYPE", "File", "File type is not allowed. Allowed types: PDF, JPEG, PNG, DOCX, XLSX, TXT, CSV."));
        }

        if (fileSizeBytes is <= 0 or > DocumentRules.MaxFileSizeBytes)
        {
            errors.Add(new DomainError("DOCUMENT_SIZE", "File", "File must not be empty and must not exceed 50 MB."));
        }

        if (notes is { Length: > DocumentRules.MaxNotesLength })
        {
            errors.Add(new DomainError("DOCUMENT_NOTES", "Notes", $"Notes must be at most {DocumentRules.MaxNotesLength} characters."));
        }

        if (errors.Count > 0)
        {
            throw new DomainException(errors);
        }

        var document = new ClaimDocument(SequentialGuid.NewGuid());
        var safeName = FileNameSanitizer.Sanitize(fileName);

        document.ClaimId = claim.Id;
        document.OrganisationId = claim.OrganisationId;
        document.DocumentType = documentType;
        document.DocumentName = safeName;
        document.BlobPath = string.Create(CultureInfo.InvariantCulture, $"{claim.OrganisationId}/{claim.Id}/{document.Id}/{safeName}");
        document.StorageProvider = storageProvider;
        document.ContentType = contentType!.ToLowerInvariant();
        document.FileSizeBytes = fileSizeBytes;
        document.UploadedAt = now;
        document.UploadedByUserId = uploadedBy.UserId;
        document.Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();

        document.Raise(new ClaimDocumentUploaded(
            claim.Id, claim.OrganisationId, uploadedBy.UserId, now, document.Id, safeName, documentType, fileSizeBytes));

        claim.RecordActivity();
        return document;
    }
}

public interface IClaimDocumentRepository
{
    Task<ClaimDocument?> GetByIdAsync(Guid documentId, CancellationToken cancellationToken = default);

    void Add(ClaimDocument document);
}

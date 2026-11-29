using System.Globalization;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Documents.Events;
using ClaimsModule.Domain.Shared;

namespace ClaimsModule.Domain.Documents;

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

using ClaimsModule.Domain.Claims.Events;
using ClaimsModule.Domain.Common;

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

/// <summary>
/// Metadata of a document attached to a claim (§9.7); the bytes live in blob storage. Its own small aggregate:
/// documents share no invariants with the claim beyond belonging to it.
/// </summary>
public sealed class ClaimDocument : AggregateRoot
{
    private ClaimDocument()
    {
    }

    public Guid ClaimId { get; private set; }

    public Guid OrganisationId { get; private set; }

    public DocumentType DocumentType { get; private set; }

    public string DocumentName { get; private set; } = string.Empty;

    /// <summary>Path inside the claim-documents container: {organisationId}/{claimId}/{documentId}/{fileName} (Q-31).</summary>
    public string BlobPath { get; private set; } = string.Empty;

    public string ContentType { get; private set; } = string.Empty;

    public long FileSizeBytes { get; private set; }

    public DateTimeOffset UploadedAt { get; private set; }

    public Guid? UploadedByUserId { get; private set; }

    public string? Notes { get; private set; }
}

public interface IClaimDocumentRepository
{
    Task<ClaimDocument?> GetByIdAsync(Guid documentId, CancellationToken cancellationToken = default);

    void Add(ClaimDocument document);
}

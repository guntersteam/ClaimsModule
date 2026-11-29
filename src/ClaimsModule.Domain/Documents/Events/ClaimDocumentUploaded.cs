using ClaimsModule.Domain.Claims.Events;

namespace ClaimsModule.Domain.Documents.Events;

public sealed record ClaimDocumentUploaded(
    Guid ClaimId,
    Guid OrganisationId,
    Guid? ActorUserId,
    DateTimeOffset OccurredAt,
    Guid DocumentId,
    string DocumentName,
    DocumentType DocumentType,
    long FileSizeBytes) : ClaimDomainEvent(ClaimId, OrganisationId, ActorUserId, OccurredAt);

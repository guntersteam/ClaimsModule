namespace ClaimsModule.Domain.Claims.Events;

public sealed record ClaimClosed(
    Guid ClaimId,
    Guid OrganisationId,
    Guid? ActorUserId,
    DateTimeOffset OccurredAt,
    string ClosureReason,
    bool AcknowledgedOpenReserves) : ClaimDomainEvent(ClaimId, OrganisationId, ActorUserId, OccurredAt);

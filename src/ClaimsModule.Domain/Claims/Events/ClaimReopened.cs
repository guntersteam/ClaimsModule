namespace ClaimsModule.Domain.Claims.Events;

public sealed record ClaimReopened(
    Guid ClaimId,
    Guid OrganisationId,
    Guid? ActorUserId,
    DateTimeOffset OccurredAt,
    string ReopenReason) : ClaimDomainEvent(ClaimId, OrganisationId, ActorUserId, OccurredAt);

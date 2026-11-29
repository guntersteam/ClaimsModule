namespace ClaimsModule.Domain.Claims.Events;

public sealed record ClaimStatusChanged(
    Guid ClaimId,
    Guid OrganisationId,
    Guid? ActorUserId,
    DateTimeOffset OccurredAt,
    ClaimStatus From,
    ClaimStatus To,
    string? Reason,
    Guid? AssignedHandlerId) : ClaimDomainEvent(ClaimId, OrganisationId, ActorUserId, OccurredAt);

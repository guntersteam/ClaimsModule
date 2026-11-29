namespace ClaimsModule.Domain.Claims.Events;

public sealed record ReserveLimitOverrideGranted(
    Guid ClaimId,
    Guid OrganisationId,
    Guid? ActorUserId,
    DateTimeOffset OccurredAt) : ClaimDomainEvent(ClaimId, OrganisationId, ActorUserId, OccurredAt);

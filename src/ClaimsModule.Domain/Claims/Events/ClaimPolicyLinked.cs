namespace ClaimsModule.Domain.Claims.Events;

public sealed record ClaimPolicyLinked(
    Guid ClaimId,
    Guid OrganisationId,
    Guid? ActorUserId,
    DateTimeOffset OccurredAt,
    PolicyReference? PreviousPolicy,
    PolicyReference Policy) : ClaimDomainEvent(ClaimId, OrganisationId, ActorUserId, OccurredAt);

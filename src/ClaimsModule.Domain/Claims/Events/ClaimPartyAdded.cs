namespace ClaimsModule.Domain.Claims.Events;

public sealed record ClaimPartyAdded(
    Guid ClaimId,
    Guid OrganisationId,
    Guid? ActorUserId,
    DateTimeOffset OccurredAt,
    Guid PartyId,
    PartyRole Role,
    string DisplayName) : ClaimDomainEvent(ClaimId, OrganisationId, ActorUserId, OccurredAt);

namespace ClaimsModule.Domain.Claims.Events;

public sealed record ClaimCreated(
    Guid ClaimId,
    Guid OrganisationId,
    Guid? ActorUserId,
    DateTimeOffset OccurredAt,
    string ClaimNumber,
    Guid? PolicyId,
    string CauseOfLossCode,
    DateTimeOffset LossDate,
    int PartyCount,
    int RiskObjectCount) : ClaimDomainEvent(ClaimId, OrganisationId, ActorUserId, OccurredAt);

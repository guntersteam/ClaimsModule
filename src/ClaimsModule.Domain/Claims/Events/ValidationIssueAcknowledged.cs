namespace ClaimsModule.Domain.Claims.Events;

public sealed record ValidationIssueAcknowledged(
    Guid ClaimId,
    Guid OrganisationId,
    Guid? ActorUserId,
    DateTimeOffset OccurredAt,
    Guid IssueId,
    string RuleCode,
    string Message) : ClaimDomainEvent(ClaimId, OrganisationId, ActorUserId, OccurredAt);

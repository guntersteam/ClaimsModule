namespace ClaimsModule.Domain.Claims.Events;

public sealed record ValidationIssueRaised(
    Guid ClaimId,
    Guid OrganisationId,
    Guid? ActorUserId,
    DateTimeOffset OccurredAt,
    Guid IssueId,
    string RuleCode,
    ValidationSeverity Severity,
    string Field,
    string Message) : ClaimDomainEvent(ClaimId, OrganisationId, ActorUserId, OccurredAt);

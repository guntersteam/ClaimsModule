using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Claims.Events;

public abstract record ClaimDomainEvent(Guid ClaimId, Guid OrganisationId, Guid? ActorUserId, DateTimeOffset OccurredAt)
    : DomainEvent(OccurredAt);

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

public sealed record ClaimStatusChanged(
    Guid ClaimId,
    Guid OrganisationId,
    Guid? ActorUserId,
    DateTimeOffset OccurredAt,
    ClaimStatus From,
    ClaimStatus To,
    string? Reason,
    Guid? AssignedHandlerId) : ClaimDomainEvent(ClaimId, OrganisationId, ActorUserId, OccurredAt);

public sealed record ClaimClosed(
    Guid ClaimId,
    Guid OrganisationId,
    Guid? ActorUserId,
    DateTimeOffset OccurredAt,
    string ClosureReason,
    bool AcknowledgedOpenReserves) : ClaimDomainEvent(ClaimId, OrganisationId, ActorUserId, OccurredAt);

public sealed record ClaimReopened(
    Guid ClaimId,
    Guid OrganisationId,
    Guid? ActorUserId,
    DateTimeOffset OccurredAt,
    string ReopenReason) : ClaimDomainEvent(ClaimId, OrganisationId, ActorUserId, OccurredAt);

public sealed record ClaimPartyAdded(
    Guid ClaimId,
    Guid OrganisationId,
    Guid? ActorUserId,
    DateTimeOffset OccurredAt,
    Guid PartyId,
    PartyRole Role,
    string DisplayName) : ClaimDomainEvent(ClaimId, OrganisationId, ActorUserId, OccurredAt);

public sealed record ClaimPartyRemoved(
    Guid ClaimId,
    Guid OrganisationId,
    Guid? ActorUserId,
    DateTimeOffset OccurredAt,
    Guid PartyId,
    PartyRole Role,
    string DisplayName) : ClaimDomainEvent(ClaimId, OrganisationId, ActorUserId, OccurredAt);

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

public sealed record ValidationIssueAcknowledged(
    Guid ClaimId,
    Guid OrganisationId,
    Guid? ActorUserId,
    DateTimeOffset OccurredAt,
    Guid IssueId,
    string RuleCode,
    string Message) : ClaimDomainEvent(ClaimId, OrganisationId, ActorUserId, OccurredAt);

public sealed record ClaimHandlerAssigned(
    Guid ClaimId,
    Guid OrganisationId,
    Guid? ActorUserId,
    DateTimeOffset OccurredAt,
    Guid? PreviousHandlerId,
    string? PreviousHandlerName,
    Guid HandlerId,
    string HandlerName) : ClaimDomainEvent(ClaimId, OrganisationId, ActorUserId, OccurredAt);

public sealed record ClaimPolicyLinked(
    Guid ClaimId,
    Guid OrganisationId,
    Guid? ActorUserId,
    DateTimeOffset OccurredAt,
    PolicyReference? PreviousPolicy,
    PolicyReference Policy) : ClaimDomainEvent(ClaimId, OrganisationId, ActorUserId, OccurredAt);

public sealed record ClaimNotesUpdated(
    Guid ClaimId,
    Guid OrganisationId,
    Guid? ActorUserId,
    DateTimeOffset OccurredAt,
    string? PreviousNotes,
    string? Notes) : ClaimDomainEvent(ClaimId, OrganisationId, ActorUserId, OccurredAt);

public sealed record ReserveLimitOverrideGranted(
    Guid ClaimId,
    Guid OrganisationId,
    Guid? ActorUserId,
    DateTimeOffset OccurredAt) : ClaimDomainEvent(ClaimId, OrganisationId, ActorUserId, OccurredAt);

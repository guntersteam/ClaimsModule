using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Claims.Events;

/// <summary>Base for every event in the Claims context: all of them concern exactly one claim.</summary>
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
    ValidationIssue Issue) : ClaimDomainEvent(ClaimId, OrganisationId, ActorUserId, OccurredAt);

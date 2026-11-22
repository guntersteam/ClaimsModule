using ClaimsModule.Domain.Claims.Events;
using ClaimsModule.Domain.Shared;

namespace ClaimsModule.Domain.Reserves.Events;

public abstract record ReserveDomainEvent(
    Guid ClaimId,
    Guid OrganisationId,
    Guid? ActorUserId,
    DateTimeOffset OccurredAt,
    Guid ReserveComponentId,
    Guid ReserveTransactionId,
    ReserveComponentType Component) : ClaimDomainEvent(ClaimId, OrganisationId, ActorUserId, OccurredAt);

/// <summary>
/// Raised when a reserve transaction starts counting towards the balance (auto-approved or approved). After commit
/// this becomes the integration signal for the General Ledger posting job.
/// </summary>
public interface IReserveTransactionBecameEffective
{
    Guid ClaimId { get; }

    Guid ReserveTransactionId { get; }

    string IdempotencyKey { get; }
}

public sealed record ReserveTransactionSubmitted(
    Guid ClaimId,
    Guid OrganisationId,
    Guid? ActorUserId,
    DateTimeOffset OccurredAt,
    Guid ReserveComponentId,
    Guid ReserveTransactionId,
    ReserveComponentType Component,
    ReserveTransactionType TransactionType,
    Money Delta,
    AuthorityLevel RequiredAuthority,
    ApprovalStatus ApprovalStatus,
    string ChangeReason)
    : ReserveDomainEvent(ClaimId, OrganisationId, ActorUserId, OccurredAt, ReserveComponentId, ReserveTransactionId, Component);

public sealed record ReserveTransactionAutoApproved(
    Guid ClaimId,
    Guid OrganisationId,
    Guid? ActorUserId,
    DateTimeOffset OccurredAt,
    Guid ReserveComponentId,
    Guid ReserveTransactionId,
    ReserveComponentType Component,
    Money Delta,
    Money PreviousBalance,
    Money NewBalance,
    string IdempotencyKey)
    : ReserveDomainEvent(ClaimId, OrganisationId, ActorUserId, OccurredAt, ReserveComponentId, ReserveTransactionId, Component),
      IReserveTransactionBecameEffective;

public sealed record ReserveTransactionApproved(
    Guid ClaimId,
    Guid OrganisationId,
    Guid? ActorUserId,
    DateTimeOffset OccurredAt,
    Guid ReserveComponentId,
    Guid ReserveTransactionId,
    ReserveComponentType Component,
    Money Delta,
    Money PreviousBalance,
    Money NewBalance,
    string IdempotencyKey)
    : ReserveDomainEvent(ClaimId, OrganisationId, ActorUserId, OccurredAt, ReserveComponentId, ReserveTransactionId, Component),
      IReserveTransactionBecameEffective;

public sealed record ReserveTransactionRejected(
    Guid ClaimId,
    Guid OrganisationId,
    Guid? ActorUserId,
    DateTimeOffset OccurredAt,
    Guid ReserveComponentId,
    Guid ReserveTransactionId,
    ReserveComponentType Component,
    Money Delta,
    string RejectionReason)
    : ReserveDomainEvent(ClaimId, OrganisationId, ActorUserId, OccurredAt, ReserveComponentId, ReserveTransactionId, Component);

public sealed record ReserveTransactionRetracted(
    Guid ClaimId,
    Guid OrganisationId,
    Guid? ActorUserId,
    DateTimeOffset OccurredAt,
    Guid ReserveComponentId,
    Guid ReserveTransactionId,
    ReserveComponentType Component,
    Money Delta)
    : ReserveDomainEvent(ClaimId, OrganisationId, ActorUserId, OccurredAt, ReserveComponentId, ReserveTransactionId, Component);

public sealed record ReserveTransactionPosted(
    Guid ClaimId,
    Guid OrganisationId,
    Guid? ActorUserId,
    DateTimeOffset OccurredAt,
    Guid ReserveComponentId,
    Guid ReserveTransactionId,
    ReserveComponentType Component,
    Money Delta,
    string IdempotencyKey,
    string? JobId)
    : ReserveDomainEvent(ClaimId, OrganisationId, ActorUserId, OccurredAt, ReserveComponentId, ReserveTransactionId, Component);

public sealed record ReserveTransactionPostingFailed(
    Guid ClaimId,
    Guid OrganisationId,
    Guid? ActorUserId,
    DateTimeOffset OccurredAt,
    Guid ReserveComponentId,
    Guid ReserveTransactionId,
    ReserveComponentType Component,
    Money Delta,
    string IdempotencyKey,
    string FailureReason)
    : ReserveDomainEvent(ClaimId, OrganisationId, ActorUserId, OccurredAt, ReserveComponentId, ReserveTransactionId, Component);

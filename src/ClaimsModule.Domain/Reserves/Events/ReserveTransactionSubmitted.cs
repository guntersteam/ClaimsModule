using ClaimsModule.Domain.Shared;

namespace ClaimsModule.Domain.Reserves.Events;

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

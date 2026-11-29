using ClaimsModule.Domain.Shared;

namespace ClaimsModule.Domain.Reserves.Events;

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
    string? JobId,
    string FailureReason)
    : ReserveDomainEvent(ClaimId, OrganisationId, ActorUserId, OccurredAt, ReserveComponentId, ReserveTransactionId, Component);

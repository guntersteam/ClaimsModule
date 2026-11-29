namespace ClaimsModule.Domain.Reserves.Events;

public sealed record ReserveTransactionPostingRetried(
    Guid ClaimId,
    Guid OrganisationId,
    Guid? ActorUserId,
    DateTimeOffset OccurredAt,
    Guid ReserveComponentId,
    Guid ReserveTransactionId,
    ReserveComponentType Component,
    string IdempotencyKey,
    string? PreviousFailureReason)
    : ReserveDomainEvent(ClaimId, OrganisationId, ActorUserId, OccurredAt, ReserveComponentId, ReserveTransactionId, Component),
      IGlPostingRequired;

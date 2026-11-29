using ClaimsModule.Domain.Shared;

namespace ClaimsModule.Domain.Reserves.Events;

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
      IGlPostingRequired;

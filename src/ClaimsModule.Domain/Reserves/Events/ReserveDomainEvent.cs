using ClaimsModule.Domain.Claims.Events;

namespace ClaimsModule.Domain.Reserves.Events;

public abstract record ReserveDomainEvent(
    Guid ClaimId,
    Guid OrganisationId,
    Guid? ActorUserId,
    DateTimeOffset OccurredAt,
    Guid ReserveComponentId,
    Guid ReserveTransactionId,
    ReserveComponentType Component) : ClaimDomainEvent(ClaimId, OrganisationId, ActorUserId, OccurredAt);

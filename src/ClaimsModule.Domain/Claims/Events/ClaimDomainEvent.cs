using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Claims.Events;

public abstract record ClaimDomainEvent(Guid ClaimId, Guid OrganisationId, Guid? ActorUserId, DateTimeOffset OccurredAt)
    : DomainEvent(OccurredAt);

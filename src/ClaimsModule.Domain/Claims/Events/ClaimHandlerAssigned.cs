namespace ClaimsModule.Domain.Claims.Events;

public sealed record ClaimHandlerAssigned(
    Guid ClaimId,
    Guid OrganisationId,
    Guid? ActorUserId,
    DateTimeOffset OccurredAt,
    Guid? PreviousHandlerId,
    string? PreviousHandlerName,
    Guid HandlerId,
    string HandlerName) : ClaimDomainEvent(ClaimId, OrganisationId, ActorUserId, OccurredAt);

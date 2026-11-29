namespace ClaimsModule.Domain.Claims.Events;

public sealed record ClaimNotesUpdated(
    Guid ClaimId,
    Guid OrganisationId,
    Guid? ActorUserId,
    DateTimeOffset OccurredAt,
    string? PreviousNotes,
    string? Notes) : ClaimDomainEvent(ClaimId, OrganisationId, ActorUserId, OccurredAt);

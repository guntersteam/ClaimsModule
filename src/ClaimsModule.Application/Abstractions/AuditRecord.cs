namespace ClaimsModule.Application.Abstractions;

public sealed record AuditRecord(
    Guid OrganisationId,
    Guid ClaimId,
    string EventType,
    string Description,
    object? OldValue = null,
    object? NewValue = null,
    Guid? RelatedEntityId = null,
    string? RelatedEntityType = null,
    Guid? ActorUserId = null,
    DateTimeOffset? OccurredAt = null);

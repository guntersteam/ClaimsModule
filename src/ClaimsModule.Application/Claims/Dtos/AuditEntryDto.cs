namespace ClaimsModule.Application.Claims.Dtos;

public sealed record AuditEntryDto(
    Guid AuditLogId,
    string EventType,
    string Description,
    string? OldValue,
    string? NewValue,
    Guid? RelatedEntityId,
    string? RelatedEntityType,
    Guid CorrelationId,
    DateTimeOffset CreatedAt,
    Guid? CreatedByUserId);

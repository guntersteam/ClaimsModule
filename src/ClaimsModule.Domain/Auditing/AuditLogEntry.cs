using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Auditing;

public sealed class AuditLogEntry : Entity
{
    private AuditLogEntry()
    {
    }

    private AuditLogEntry(Guid id)
        : base(id)
    {
    }

    public Guid OrganisationId { get; private init; }

    public Guid ClaimId { get; private init; }

    public string EventType { get; private init; } = string.Empty;

    public string Description { get; private init; } = string.Empty;

    public string? OldValue { get; private init; }

    public string? NewValue { get; private init; }

    public Guid? RelatedEntityId { get; private init; }

    public string? RelatedEntityType { get; private init; }

    public Guid CorrelationId { get; private init; }

    public DateTimeOffset CreatedAt { get; private init; }

    public Guid? CreatedByUserId { get; private init; }

    public static AuditLogEntry Create(
        Guid organisationId,
        Guid claimId,
        string eventType,
        string description,
        string? oldValue,
        string? newValue,
        Guid? relatedEntityId,
        string? relatedEntityType,
        Guid correlationId,
        DateTimeOffset createdAt,
        Guid? createdByUserId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(eventType);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);

        return new AuditLogEntry(SequentialGuid.NewGuid())
        {
            OrganisationId = organisationId,
            ClaimId = claimId,
            EventType = eventType,
            Description = description,
            OldValue = oldValue,
            NewValue = newValue,
            RelatedEntityId = relatedEntityId,
            RelatedEntityType = relatedEntityType,
            CorrelationId = correlationId,
            CreatedAt = createdAt.ToUniversalTime(),
            CreatedByUserId = createdByUserId,
        };
    }
}

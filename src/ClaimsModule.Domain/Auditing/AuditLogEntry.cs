using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Auditing;

public static class AuditEventType
{
    public const string ClaimCreated = "CLAIM_CREATED";
    public const string StatusChanged = "STATUS_CHANGED";
    public const string PartyAdded = "PARTY_ADDED";
    public const string PartyRemoved = "PARTY_REMOVED";
    public const string ReserveCreated = "RESERVE_CREATED";
    public const string ReserveAutoApproved = "RESERVE_AUTO_APPROVED";
    public const string ReserveApproved = "RESERVE_APPROVED";
    public const string ReserveRejected = "RESERVE_REJECTED";
    public const string ReserveRetracted = "RESERVE_RETRACTED";
    public const string GlPostingSimulated = "GL_POSTING_SIMULATED";
    public const string GlPostingFailed = "GL_POSTING_FAILED";
    public const string DocumentUploaded = "DOCUMENT_UPLOADED";
    public const string ClaimClosed = "CLAIM_CLOSED";
    public const string ClaimReopened = "CLAIM_REOPENED";
    public const string SlaBreachDetected = "SLA_BREACH_DETECTED";
    public const string ValidationIssueAdded = "VALIDATION_ISSUE_ADDED";
    public const string ValidationIssueAcknowledged = "VALIDATION_ISSUE_ACKNOWLEDGED";
    public const string HandlerAssigned = "HANDLER_ASSIGNED";
    public const string PolicyLinked = "POLICY_LINKED";
    public const string NotesUpdated = "NOTES_UPDATED";
    public const string ReserveLimitOverrideGranted = "RESERVE_LIMIT_OVERRIDE_GRANTED";
    public const string GlPostingRetried = "GL_POSTING_RETRIED";
}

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

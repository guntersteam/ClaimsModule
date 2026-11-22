using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Auditing;

/// <summary>Audit event types (§14.1).</summary>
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
}

/// <summary>
/// Immutable, append-only record of a business action on a claim (§9.8, §14). Never updated or deleted (BR-A-01);
/// written only through the audit log service (§14.2).
/// </summary>
public sealed class AuditLogEntry : Entity
{
    private AuditLogEntry()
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

    public Guid? CorrelationId { get; private init; }

    public DateTimeOffset CreatedAt { get; private init; }

    public Guid? CreatedByUserId { get; private init; }
}

using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Claims;

// A finding recorded against a claim. It keeps its identity (and acknowledgement) for as long as the same rule fires
// for the same inputs; when the inputs change it is replaced by a new, unacknowledged issue.
public sealed class ValidationIssue
{
    private ValidationIssue()
    {
    }

    private ValidationIssue(ValidationFinding finding)
    {
        IssueId = SequentialGuid.NewGuid();
        RuleCode = finding.RuleCode;
        Severity = finding.Severity;
        Field = finding.Field;
        Message = finding.Message;
        InputFingerprint = finding.InputFingerprint;
    }

    public Guid IssueId { get; private set; }

    public string RuleCode { get; private set; } = string.Empty;

    public ValidationSeverity Severity { get; private set; }

    public string Field { get; private set; } = string.Empty;

    public string Message { get; private set; } = string.Empty;

    public string? InputFingerprint { get; private set; }

    public DateTimeOffset? AcknowledgedAt { get; private set; }

    public Guid? AcknowledgedByUserId { get; private set; }

    public bool IsCritical => Severity == ValidationSeverity.Critical;

    public bool IsAcknowledged => AcknowledgedAt is not null;

    public DomainError ToError() => new(RuleCode, Field, Message);

    internal static ValidationIssue From(ValidationFinding finding) => new(finding);

    internal bool Matches(ValidationFinding finding) =>
        RuleCode == finding.RuleCode && Field == finding.Field && InputFingerprint == finding.InputFingerprint;

    internal void Acknowledge(Guid userId, DateTimeOffset now)
    {
        AcknowledgedAt = now;
        AcknowledgedByUserId = userId;
    }
}

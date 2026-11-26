using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Claims;

public sealed record ValidationFinding(
    string RuleCode,
    ValidationSeverity Severity,
    string Field,
    string Message,
    string? InputFingerprint = null)
{
    public bool IsCritical => Severity == ValidationSeverity.Critical;

    public DomainError ToError() => new(RuleCode, Field, Message);

    public ValidationFinding For(string inputFingerprint) => this with { InputFingerprint = inputFingerprint };
}

public static class ClaimRules
{
    public static readonly ValidationFinding LossDateInFuture =
        new("BR-C-01", ValidationSeverity.Critical, "LossDate", "Loss date cannot be in the future.");

    public static readonly ValidationFinding LossDateOutsidePolicyPeriod =
        new("BR-C-02", ValidationSeverity.Warning, "LossDate", "Loss date is outside the policy effective period.");

    public static readonly ValidationFinding ClaimantRequired =
        new("BR-C-03", ValidationSeverity.Critical, "ClaimParties", "At least one Claimant party is required to open a claim.");

    public static readonly ValidationFinding CauseOfLossInvalid =
        new("BR-C-05", ValidationSeverity.Critical, "CauseOfLossCode", "Cause of loss code is not recognised or is inactive.");

    public static readonly ValidationFinding NoPolicyLinked =
        new("BR-C-06", ValidationSeverity.Warning, "PolicyId", "No policy linked. Policy must be associated before reserves can be set.");

    public static readonly ValidationFinding LossDescriptionTooShort =
        new("BR-C-07", ValidationSeverity.Critical, "LossDescription", "Loss description is required and must be at least 20 characters.");

    public static readonly ValidationFinding NoRiskObjects =
        new("FNOL-W-01", ValidationSeverity.Warning, "RiskObjects", "No risk objects are linked to the claim.");

    public static bool RequiresAcknowledgementToOpen(string ruleCode) => ruleCode == LossDateOutsidePolicyPeriod.RuleCode;
}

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

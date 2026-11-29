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

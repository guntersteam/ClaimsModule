namespace ClaimsModule.Domain.Claims;

/// <summary>
/// A rule finding recorded against a claim (§5.4). Identified by (RuleCode, Field); the set of issues is replaced each
/// time the claim is re-evaluated.
/// </summary>
public sealed record ValidationIssue(string RuleCode, ValidationSeverity Severity, string Field, string Message);

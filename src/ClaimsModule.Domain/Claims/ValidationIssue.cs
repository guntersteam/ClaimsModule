namespace ClaimsModule.Domain.Claims;

public sealed record ValidationIssue(string RuleCode, ValidationSeverity Severity, string Field, string Message);

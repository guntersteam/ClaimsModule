using ClaimsModule.Domain.Claims;

namespace ClaimsModule.Application.Claims.Dtos;

public sealed record ValidationIssueDto(
    Guid IssueId,
    string RuleCode,
    ValidationSeverity Severity,
    string Field,
    string Message,
    bool IsAcknowledged,
    DateTimeOffset? AcknowledgedAt,
    Guid? AcknowledgedByUserId);

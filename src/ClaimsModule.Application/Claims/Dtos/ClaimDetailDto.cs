using ClaimsModule.Application.Documents.Dtos;
using ClaimsModule.Application.Reserves.Dtos;
using ClaimsModule.Domain.Claims;

namespace ClaimsModule.Application.Claims.Dtos;

public sealed record ClaimDetailDto(
    Guid ClaimId,
    string ClaimNumber,
    ClaimStatus Status,
    IReadOnlyList<ClaimStatus> ValidNextStatuses,
    ClaimSeverity? Severity,
    DateTimeOffset ReportedDate,
    Guid? PolicyId,
    string? PolicyNumber,
    string? ClientName,
    Guid? AssignedHandlerId,
    string? AssignedHandlerName,
    bool ReserveLimitOverride,
    DateTimeOffset? ClosedAt,
    string? ClosureReason,
    string? Notes,
    bool IsSlaBreached,
    LossEventDto LossEvent,
    IReadOnlyList<PartyDto> Parties,
    IReadOnlyList<RiskObjectDto> RiskObjects,
    IReadOnlyList<ValidationIssueDto> ValidationIssues,
    IReadOnlyList<ReserveComponentSummaryDto> Reserves,
    IReadOnlyList<DocumentDto> Documents,
    IReadOnlyList<AuditEntryDto> RecentAuditEntries);

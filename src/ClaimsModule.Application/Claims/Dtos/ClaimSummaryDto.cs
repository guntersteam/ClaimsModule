using ClaimsModule.Domain.Claims;

namespace ClaimsModule.Application.Claims.Dtos;

public sealed record ClaimSummaryDto(
    Guid ClaimId,
    string ClaimNumber,
    string? PolicyNumber,
    string? ClientName,
    DateTimeOffset LossDate,
    string CauseOfLossCode,
    string? CauseOfLossName,
    ClaimStatus Status,
    Guid? AssignedHandlerId,
    string? AssignedHandlerName,
    DateTimeOffset ReportedDate,
    decimal TotalReserves,
    bool IsSlaBreached);

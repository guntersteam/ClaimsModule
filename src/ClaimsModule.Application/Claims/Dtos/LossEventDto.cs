namespace ClaimsModule.Application.Claims.Dtos;

public sealed record LossEventDto(
    DateTimeOffset LossDate,
    string LossDescription,
    string? LossLocation,
    string CauseOfLossCode,
    string? CauseOfLossName,
    decimal? EstimatedLossAmount,
    DateTimeOffset ReportDate,
    string? PoliceReportNumber);

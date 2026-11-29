using ClaimsModule.Domain.Shared;

namespace ClaimsModule.Domain.Claims;

public sealed record LossDetails(
    DateTimeOffset LossDate,
    string LossDescription,
    string? LossLocation,
    string CauseOfLossCode,
    Money? EstimatedLossAmount,
    string? PoliceReportNumber);

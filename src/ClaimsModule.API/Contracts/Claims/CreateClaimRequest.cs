using ClaimsModule.Application.Claims.Commands.CreateClaim;

namespace ClaimsModule.API.Contracts.Claims;

public sealed record CreateClaimRequest(
    Guid? PolicyId,
    DateTimeOffset LossDate,
    string LossDescription,
    string? LossLocation,
    string CauseOfLossCode,
    decimal? EstimatedLossAmount,
    string? PoliceReportNumber,
    IReadOnlyList<CreateClaimPartyDto>? Parties,
    IReadOnlyList<CreateClaimRiskObjectDto>? RiskObjects,
    InitialReserveDto? InitialReserve,
    string? Notes);

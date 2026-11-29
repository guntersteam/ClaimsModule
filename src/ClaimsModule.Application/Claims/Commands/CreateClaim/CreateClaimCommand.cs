using ClaimsModule.Application.Abstractions.Messaging;

namespace ClaimsModule.Application.Claims.Commands.CreateClaim;

public sealed record CreateClaimCommand(
    Guid? PolicyId,
    DateTimeOffset LossDate,
    string LossDescription,
    string? LossLocation,
    string CauseOfLossCode,
    decimal? EstimatedLossAmount,
    string? PoliceReportNumber,
    IReadOnlyList<CreateClaimPartyDto> Parties,
    IReadOnlyList<CreateClaimRiskObjectDto> RiskObjects,
    InitialReserveDto? InitialReserve,
    string? Notes) : ICommand<CreateClaimResult>;

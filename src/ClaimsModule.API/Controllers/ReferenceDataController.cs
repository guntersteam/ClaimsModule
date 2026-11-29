using ClaimsModule.Application.ReferenceData.Dtos;
using ClaimsModule.Application.ReferenceData.Queries.GetReserveAuthorityThresholds;
using ClaimsModule.Application.ReferenceData.Queries.ListCauseOfLossCodes;
using ClaimsModule.Application.ReferenceData.Queries.ListClaimStatuses;
using ClaimsModule.Domain.ReferenceData;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ClaimsModule.API.Controllers;

[ApiController]
[Route("api/reference")]
public sealed class ReferenceDataController(ISender sender) : ControllerBase
{
    [HttpGet("cause-of-loss-codes")]
    public Task<IReadOnlyList<CauseOfLossCodeDto>> CauseOfLossCodes(PerilCategory? perilCategory, CancellationToken cancellationToken) =>
        sender.Send(new ListCauseOfLossCodesQuery(perilCategory), cancellationToken);

    [HttpGet("claim-statuses")]
    public Task<IReadOnlyList<ClaimStatusDto>> ClaimStatuses(CancellationToken cancellationToken) =>
        sender.Send(new ListClaimStatusesQuery(), cancellationToken);

    [HttpGet("reserve-authority-thresholds")]
    public Task<ReserveAuthorityThresholdsDto> ReserveAuthorityThresholds(CancellationToken cancellationToken) =>
        sender.Send(new GetReserveAuthorityThresholdsQuery(), cancellationToken);
}

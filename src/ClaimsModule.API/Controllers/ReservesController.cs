using ClaimsModule.API.Auth;
using ClaimsModule.API.Contracts.Reserves;
using ClaimsModule.Application.Reserves.Commands.DecideReserveTransaction;
using ClaimsModule.Application.Reserves.Commands.RetryReservePosting;
using ClaimsModule.Application.Reserves.Commands.SubmitReserveTransaction;
using ClaimsModule.Application.Reserves.Dtos;
using ClaimsModule.Application.Reserves.Queries.GetClaimReserves;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClaimsModule.API.Controllers;

[ApiController]
[Route("api/claims/{claimId:guid}/reserves")]
public sealed class ReservesController(ISender sender) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<ReserveTransactionResult>> Submit(Guid claimId, SubmitReserveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new SubmitReserveTransactionCommand(claimId, request.Component, request.TransactionType, request.Amount, request.ChangeReason),
            cancellationToken);
        return CreatedAtAction(nameof(Get), new { claimId }, result);
    }

    [HttpGet]
    public Task<ClaimReservesDto> Get(Guid claimId, CancellationToken cancellationToken) =>
        sender.Send(new GetClaimReservesQuery(claimId), cancellationToken);

    [HttpPost("{transactionId:guid}/approve")]
    [Authorize(Policy = Policies.SupervisorOrManager)]
    public Task<ReserveTransactionDto> Approve(Guid claimId, Guid transactionId, CancellationToken cancellationToken) =>
        sender.Send(new DecideReserveTransactionCommand(claimId, transactionId, ReserveDecision.Approve, null), cancellationToken);

    [HttpPost("{transactionId:guid}/reject")]
    [Authorize(Policy = Policies.SupervisorOrManager)]
    public Task<ReserveTransactionDto> Reject(Guid claimId, Guid transactionId, RejectReserveRequest request, CancellationToken cancellationToken) =>
        sender.Send(new DecideReserveTransactionCommand(claimId, transactionId, ReserveDecision.Reject, request.RejectionReason), cancellationToken);

    [HttpPost("{transactionId:guid}/retract")]
    public Task<ReserveTransactionDto> Retract(Guid claimId, Guid transactionId, CancellationToken cancellationToken) =>
        sender.Send(new DecideReserveTransactionCommand(claimId, transactionId, ReserveDecision.Retract, null), cancellationToken);

    [HttpPost("{transactionId:guid}/retry-posting")]
    public async Task<ActionResult<ReserveTransactionDto>> RetryPosting(Guid claimId, Guid transactionId, CancellationToken cancellationToken) =>
        Accepted(await sender.Send(new RetryReservePostingCommand(claimId, transactionId), cancellationToken));
}

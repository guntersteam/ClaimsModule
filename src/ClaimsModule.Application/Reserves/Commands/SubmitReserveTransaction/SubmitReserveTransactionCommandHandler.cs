using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Claims;
using ClaimsModule.Application.Claims.Mappings;
using ClaimsModule.Application.Common;
using ClaimsModule.Application.Reserves.Dtos;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Reserves.Services;

namespace ClaimsModule.Application.Reserves.Commands.SubmitReserveTransaction;

public sealed class SubmitReserveTransactionCommandHandler(
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    ClaimWorkspace workspace,
    IReserveComponentRepository reserveComponents,
    ReservingService reservingService,
    IUnitOfWork unitOfWork) : ICommandHandler<SubmitReserveTransactionCommand, ReserveTransactionResult>
{
    public async Task<ReserveTransactionResult> Handle(SubmitReserveTransactionCommand command, CancellationToken cancellationToken)
    {
        var actor = currentUser.RequireActor();
        var now = timeProvider.GetUtcNow();
        var claim = await workspace.LoadClaimAsync(command.ClaimId, cancellationToken);
        var components = await workspace.LoadReservesAsync(claim.Id, cancellationToken);

        var submission = reservingService.Submit(claim, components, command.Component, command.TransactionType, command.Amount, command.ChangeReason, actor, now);
        if (submission.IsNewComponent)
        {
            reserveComponents.Add(submission.Component);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new ReserveTransactionResult(
            submission.Transaction.ToDto(submission.Component.Component, now),
            submission.Warnings.Select(w => new WarningDto(w.RuleCode, w.Field, w.Message)).ToList());
    }
}

using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Claims.Dtos;
using ClaimsModule.Application.Common;
using ClaimsModule.Domain.Claims;

namespace ClaimsModule.Application.Claims.Commands.ChangeClaimStatus;

public sealed class ChangeClaimStatusCommandHandler(
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    ClaimWorkspace workspace,
    IUnitOfWork unitOfWork) : ICommandHandler<ChangeClaimStatusCommand, ClaimStatusResult>
{
    public async Task<ClaimStatusResult> Handle(ChangeClaimStatusCommand command, CancellationToken cancellationToken)
    {
        var actor = currentUser.RequireActor();
        var now = timeProvider.GetUtcNow();
        var claim = await workspace.LoadClaimAsync(command.ClaimId, cancellationToken);

        switch (command.TargetStatus)
        {
            case ClaimStatus.Open when claim.Status == ClaimStatus.UnderInvestigation:
                claim.RevertToOpen(actor, now);
                break;
            case ClaimStatus.Open:
                claim.Open(actor, await workspace.EvaluateAsync(claim, now, cancellationToken), now);
                break;
            case ClaimStatus.UnderInvestigation:
                claim.StartInvestigation(actor, now);
                break;
            case ClaimStatus.PendingPayment:
                claim.MoveToPendingPayment(actor, await workspace.LoadReservePositionAsync(claim, cancellationToken), now);
                break;
            case ClaimStatus.Closed:
                claim.Close(
                    actor,
                    await workspace.LoadReservePositionAsync(claim, cancellationToken),
                    await workspace.EvaluateAsync(claim, now, cancellationToken),
                    command.Reason,
                    command.AcknowledgeOpenReserves,
                    now);
                break;
            case ClaimStatus.Withdrawn:
                claim.Withdraw(actor, await workspace.LoadReservePositionAsync(claim, cancellationToken), command.Reason, now);
                break;
            case ClaimStatus.Reopened:
                claim.Reopen(actor, command.Reason, now);
                break;
            default:
                throw new ClaimStatusTransitionException(claim.Status, command.TargetStatus);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new ClaimStatusResult(claim.Id, claim.Status, claim.ValidNextStatuses, claim.AssignedHandlerId);
    }
}

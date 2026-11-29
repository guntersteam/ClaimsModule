using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Domain.Reserves;

namespace ClaimsModule.Application.BackgroundProcessing.Commands.MarkReservePostingFailed;

public sealed class MarkReservePostingFailedCommandHandler(
    IReserveComponentRepository components,
    TimeProvider timeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<MarkReservePostingFailedCommand, bool>
{
    public async Task<bool> Handle(MarkReservePostingFailedCommand command, CancellationToken cancellationToken)
    {
        var component = await GlPostingTarget.LoadAsync(components, command.ReserveTransactionId, command.ClaimId, command.IdempotencyKey, cancellationToken);
        if (!component.MarkPostingFailed(command.ReserveTransactionId, command.JobId, command.FailureReason, timeProvider.GetUtcNow()))
        {
            return false;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}

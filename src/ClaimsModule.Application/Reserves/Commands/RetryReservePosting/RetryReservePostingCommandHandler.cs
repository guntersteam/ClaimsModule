using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Claims;
using ClaimsModule.Application.Claims.Abstractions;
using ClaimsModule.Application.Common;
using ClaimsModule.Application.Reserves.Commands.DecideReserveTransaction;
using ClaimsModule.Application.Reserves.Dtos;
using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Reserves;

namespace ClaimsModule.Application.Reserves.Commands.RetryReservePosting;

public sealed class RetryReservePostingCommandHandler(
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    ClaimWorkspace workspace,
    IClaimQueries claimQueries,
    IUnitOfWork unitOfWork) : ICommandHandler<RetryReservePostingCommand, ReserveTransactionDto>
{
    public async Task<ReserveTransactionDto> Handle(RetryReservePostingCommand command, CancellationToken cancellationToken)
    {
        var actor = currentUser.RequireActor();
        var now = timeProvider.GetUtcNow();
        var claim = await workspace.LoadClaimAsync(command.ClaimId, cancellationToken);
        var components = await workspace.LoadReservesAsync(claim.Id, cancellationToken);
        var component = components.SingleOrDefault(c => c.ContainsTransaction(command.TransactionId))
            ?? throw new DomainEntityNotFoundException(nameof(ReserveTransaction), command.TransactionId);

        var previousFailure = await claimQueries.GetLastPostingFailureReasonAsync(command.TransactionId, cancellationToken);
        component.RetryPosting(command.TransactionId, actor, previousFailure, now);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DecideReserveTransactionCommandHandler.ToDto(components, command.TransactionId, now);
    }
}

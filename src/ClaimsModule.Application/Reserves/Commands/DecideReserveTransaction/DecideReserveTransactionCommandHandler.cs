using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Claims;
using ClaimsModule.Application.Claims.Mappings;
using ClaimsModule.Application.Common;
using ClaimsModule.Application.Reserves.Dtos;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Reserves.Services;

namespace ClaimsModule.Application.Reserves.Commands.DecideReserveTransaction;

public sealed class DecideReserveTransactionCommandHandler(
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    ClaimWorkspace workspace,
    ReservingService reservingService,
    IUnitOfWork unitOfWork) : ICommandHandler<DecideReserveTransactionCommand, ReserveTransactionDto>
{
    public async Task<ReserveTransactionDto> Handle(DecideReserveTransactionCommand command, CancellationToken cancellationToken)
    {
        var actor = currentUser.RequireActor();
        var now = timeProvider.GetUtcNow();
        var claim = await workspace.LoadClaimAsync(command.ClaimId, cancellationToken);
        var components = await workspace.LoadReservesAsync(claim.Id, cancellationToken);

        switch (command.Decision)
        {
            case ReserveDecision.Approve:
                reservingService.Approve(claim, components, command.TransactionId, actor, now);
                break;
            case ReserveDecision.Reject:
                reservingService.Reject(claim, components, command.TransactionId, actor, command.Reason, now);
                break;
            case ReserveDecision.Retract:
                reservingService.Retract(claim, components, command.TransactionId, actor, now);
                break;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ToDto(components, command.TransactionId, now);
    }

    internal static ReserveTransactionDto ToDto(IEnumerable<ReserveComponent> components, Guid transactionId, DateTimeOffset submittedAtFallback)
    {
        var component = components.Single(c => c.ContainsTransaction(transactionId));
        return component.GetTransaction(transactionId).ToDto(component.Component, submittedAtFallback);
    }
}

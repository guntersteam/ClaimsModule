using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Common;
using MediatR;

namespace ClaimsModule.Application.Claims.Commands.GrantReserveLimitOverride;

public sealed class GrantReserveLimitOverrideCommandHandler(
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    ClaimWorkspace workspace,
    IUnitOfWork unitOfWork) : ICommandHandler<GrantReserveLimitOverrideCommand, Unit>
{
    public async Task<Unit> Handle(GrantReserveLimitOverrideCommand command, CancellationToken cancellationToken)
    {
        var actor = currentUser.RequireActor();
        var claim = await workspace.LoadClaimAsync(command.ClaimId, cancellationToken);

        claim.GrantReserveLimitOverride(actor, timeProvider.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

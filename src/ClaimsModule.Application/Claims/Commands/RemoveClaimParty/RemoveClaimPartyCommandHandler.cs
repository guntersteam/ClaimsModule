using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Common;
using MediatR;

namespace ClaimsModule.Application.Claims.Commands.RemoveClaimParty;

public sealed class RemoveClaimPartyCommandHandler(
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    ClaimWorkspace workspace,
    IUnitOfWork unitOfWork) : ICommandHandler<RemoveClaimPartyCommand, Unit>
{
    public async Task<Unit> Handle(RemoveClaimPartyCommand command, CancellationToken cancellationToken)
    {
        var actor = currentUser.RequireActor();
        var claim = await workspace.LoadClaimAsync(command.ClaimId, cancellationToken);

        claim.RemoveParty(command.PartyId, actor, timeProvider.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

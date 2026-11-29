using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Claims.Dtos;
using ClaimsModule.Application.Common;
using ClaimsModule.Domain.Common;

namespace ClaimsModule.Application.Claims.Commands.AssignClaimHandler;

public sealed class AssignClaimHandlerCommandHandler(
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    IUserDirectory userDirectory,
    ClaimWorkspace workspace,
    IUnitOfWork unitOfWork) : ICommandHandler<AssignClaimHandlerCommand, ClaimStatusResult>
{
    public async Task<ClaimStatusResult> Handle(AssignClaimHandlerCommand command, CancellationToken cancellationToken)
    {
        var actor = currentUser.RequireActor();
        var organisationId = currentUser.RequireOrganisationId();
        var claim = await workspace.LoadClaimAsync(command.ClaimId, cancellationToken);

        var handler = await userDirectory.FindAsync(command.HandlerId, cancellationToken);
        if (handler is null || handler.OrganisationId != organisationId)
        {
            throw new DomainException("HANDLER_NOT_FOUND", "HandlerId", "The handler is not a known user of this organisation.");
        }

        claim.AssignHandler(handler.UserId, handler.DisplayName, actor, timeProvider.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new ClaimStatusResult(claim.Id, claim.Status, claim.ValidNextStatuses, claim.AssignedHandlerId);
    }
}

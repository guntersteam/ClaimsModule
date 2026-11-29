using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Claims.Dtos;
using ClaimsModule.Application.Claims.Mappings;
using ClaimsModule.Application.Common;

namespace ClaimsModule.Application.Claims.Commands.ValidateClaim;

public sealed class ValidateClaimCommandHandler(
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    ClaimWorkspace workspace,
    IUnitOfWork unitOfWork) : ICommandHandler<ValidateClaimCommand, IReadOnlyList<ValidationIssueDto>>
{
    public async Task<IReadOnlyList<ValidationIssueDto>> Handle(ValidateClaimCommand command, CancellationToken cancellationToken)
    {
        var actor = currentUser.RequireActor();
        var now = timeProvider.GetUtcNow();
        var claim = await workspace.LoadClaimAsync(command.ClaimId, cancellationToken);

        claim.RecordValidationResult(await workspace.EvaluateAsync(claim, now, cancellationToken), actor.UserId, now);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return claim.ValidationIssues.Select(i => i.ToDto()).ToList();
    }
}

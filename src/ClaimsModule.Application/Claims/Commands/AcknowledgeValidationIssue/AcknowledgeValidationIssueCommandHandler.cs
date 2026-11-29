using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Claims.Dtos;
using ClaimsModule.Application.Claims.Mappings;
using ClaimsModule.Application.Common;

namespace ClaimsModule.Application.Claims.Commands.AcknowledgeValidationIssue;

public sealed class AcknowledgeValidationIssueCommandHandler(
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    ClaimWorkspace workspace,
    IUnitOfWork unitOfWork) : ICommandHandler<AcknowledgeValidationIssueCommand, IReadOnlyList<ValidationIssueDto>>
{
    public async Task<IReadOnlyList<ValidationIssueDto>> Handle(AcknowledgeValidationIssueCommand command, CancellationToken cancellationToken)
    {
        var actor = currentUser.RequireActor();
        var claim = await workspace.LoadClaimAsync(command.ClaimId, cancellationToken);

        claim.AcknowledgeIssue(command.IssueId, actor, timeProvider.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return claim.ValidationIssues.Select(i => i.ToDto()).ToList();
    }
}

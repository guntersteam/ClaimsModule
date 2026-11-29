using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Claims.Dtos;
using ClaimsModule.Application.Claims.Mappings;
using ClaimsModule.Application.Common;
using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Policies;

namespace ClaimsModule.Application.Claims.Commands.LinkClaimPolicy;

public sealed class LinkClaimPolicyCommandHandler(
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    IPolicyRepository policies,
    ClaimWorkspace workspace,
    IUnitOfWork unitOfWork) : ICommandHandler<LinkClaimPolicyCommand, IReadOnlyList<ValidationIssueDto>>
{
    public async Task<IReadOnlyList<ValidationIssueDto>> Handle(LinkClaimPolicyCommand command, CancellationToken cancellationToken)
    {
        var actor = currentUser.RequireActor();
        var now = timeProvider.GetUtcNow();
        var claim = await workspace.LoadClaimAsync(command.ClaimId, cancellationToken);
        var policy = await policies.GetByIdAsync(command.PolicyId, cancellationToken)
            ?? throw new DomainException("POLICY_NOT_FOUND", "PolicyId", "Policy not found.");

        claim.LinkPolicy(policy.ToReference(), actor, await workspace.LoadReservePositionAsync(claim, cancellationToken), now);
        claim.RecordValidationResult(await workspace.EvaluateAsync(claim, now, cancellationToken), actor.UserId, now);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return claim.ValidationIssues.Select(i => i.ToDto()).ToList();
    }
}

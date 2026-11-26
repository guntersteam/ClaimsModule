using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Common;
using ClaimsModule.Domain.Claims;
using FluentValidation;

namespace ClaimsModule.Application.Claims;

public sealed record ClaimStatusResult(Guid ClaimId, ClaimStatus Status, IReadOnlyList<ClaimStatus> ValidNextStatuses, Guid? AssignedHandlerId);

// [S] §4.2–4.3, BR-ST-01..04, PUT /api/claims/{id}/status.
public sealed record ChangeClaimStatusCommand(Guid ClaimId, ClaimStatus TargetStatus, string? Reason, bool AcknowledgeOpenReserves)
    : ICommand<ClaimStatusResult>;

public sealed class ChangeClaimStatusCommandValidator : AbstractValidator<ChangeClaimStatusCommand>
{
    public ChangeClaimStatusCommandValidator()
    {
        RuleFor(c => c.TargetStatus).IsInEnum();
        RuleFor(c => c.Reason).MaximumLength(Claim.MaxReasonLength);
    }
}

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

// [S] §5.4 "may also be called explicitly via the validate endpoint" (decision P3-4).
public sealed record ValidateClaimCommand(Guid ClaimId) : ICommand<IReadOnlyList<ValidationIssueDto>>;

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

// BR-C-02 acknowledgement (decision P3-4 / narrowed Q-02).
public sealed record AcknowledgeValidationIssueCommand(Guid ClaimId, Guid IssueId) : ICommand<IReadOnlyList<ValidationIssueDto>>;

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

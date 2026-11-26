using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Common;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Policies;
using FluentValidation;
using MediatR;

namespace ClaimsModule.Application.Claims;

// [S] §10.1 POST /api/claims/{id}/parties, BR-P-02.
public sealed record AddClaimPartyCommand(
    Guid ClaimId,
    PartyRole Role,
    PartyType PartyType,
    string? FirstName,
    string? LastName,
    string? CompanyName,
    string? Email,
    string? Phone,
    string? Notes) : ICommand<PartyDto>;

public sealed class AddClaimPartyCommandValidator : AbstractValidator<AddClaimPartyCommand>
{
    public AddClaimPartyCommandValidator() =>
        RuleFor(c => new CreateClaimPartyDto(c.Role, c.PartyType, c.FirstName, c.LastName, c.CompanyName, c.Email, c.Phone, c.Notes))
            .SetValidator(new PartyInputValidator())
            .OverridePropertyName("Party");
}

public sealed class AddClaimPartyCommandHandler(
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    ClaimWorkspace workspace,
    IUnitOfWork unitOfWork) : ICommandHandler<AddClaimPartyCommand, PartyDto>
{
    public async Task<PartyDto> Handle(AddClaimPartyCommand command, CancellationToken cancellationToken)
    {
        var actor = currentUser.RequireActor();
        var claim = await workspace.LoadClaimAsync(command.ClaimId, cancellationToken);

        var party = claim.AddParty(
            new NewClaimParty(
                command.Role,
                PartyName.Create(command.PartyType, command.FirstName, command.LastName, command.CompanyName),
                ContactDetails.Create(command.Email, command.Phone),
                command.Notes),
            actor,
            timeProvider.GetUtcNow());

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return party.ToDto();
    }
}

// [S] §10.1 DELETE /api/claims/{id}/parties/{partyId}: soft remove, 422 for the last Claimant (BR-P-01).
public sealed record RemoveClaimPartyCommand(Guid ClaimId, Guid PartyId) : ICommand<Unit>;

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

// [S] §4.1 "handler set" (decision P3-4): Supervisor/Manager assign a user from the user directory.
public sealed record AssignClaimHandlerCommand(Guid ClaimId, Guid HandlerId) : ICommand<ClaimStatusResult>;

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

// BR-C-06 resolution after intake (decision P3-4): link or relink, then re-run validation.
public sealed record LinkClaimPolicyCommand(Guid ClaimId, Guid PolicyId) : ICommand<IReadOnlyList<ValidationIssueDto>>;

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

// [S] §11.3 "Claim notes field (editable)" (decision P3-4).
public sealed record UpdateClaimNotesCommand(Guid ClaimId, string? Notes) : ICommand<Unit>;

public sealed class UpdateClaimNotesCommandHandler(
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    ClaimWorkspace workspace,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateClaimNotesCommand, Unit>
{
    public async Task<Unit> Handle(UpdateClaimNotesCommand command, CancellationToken cancellationToken)
    {
        var actor = currentUser.RequireActor();
        var claim = await workspace.LoadClaimAsync(command.ClaimId, cancellationToken);

        claim.UpdateNotes(command.Notes, actor, timeProvider.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}

// BR-R-05 / [S] §3: a Manager sets the aggregate reserve-limit override on the claim (decision P3-4).
public sealed record GrantReserveLimitOverrideCommand(Guid ClaimId) : ICommand<Unit>;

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

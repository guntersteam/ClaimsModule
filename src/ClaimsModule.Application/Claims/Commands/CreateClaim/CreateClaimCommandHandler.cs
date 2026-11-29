using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Claims.Mappings;
using ClaimsModule.Application.Common;
using ClaimsModule.Application.Reserves.Dtos;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Claims.Services;
using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Policies;
using ClaimsModule.Domain.ReferenceData;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Reserves.Services;
using ClaimsModule.Domain.Shared;
using FluentValidation;

namespace ClaimsModule.Application.Claims.Commands.CreateClaim;

public sealed class CreateClaimCommandHandler(
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    IClaimRepository claims,
    IReserveComponentRepository reserveComponents,
    IPolicyRepository policies,
    ICauseOfLossCodeRepository causeOfLossCodes,
    IClaimNumberGenerator claimNumbers,
    ClaimValidator claimValidator,
    ReservingService reservingService,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateClaimCommand, CreateClaimResult>
{
    private const string DefaultInitialReserveReason = "Initial reserve at FNOL";

    public async Task<CreateClaimResult> Handle(CreateClaimCommand command, CancellationToken cancellationToken)
    {
        var actor = currentUser.RequireActor();
        var organisationId = currentUser.RequireOrganisationId();
        var now = timeProvider.GetUtcNow();

        Policy? policy = null;
        if (command.PolicyId is { } policyId)
        {
            policy = await policies.GetByIdAsync(policyId, cancellationToken) ?? throw new NotFoundException(nameof(Policy), policyId);
        }

        var causeOfLoss = await causeOfLossCodes.GetByCodeAsync(command.CauseOfLossCode, cancellationToken);

        // Drawn inside the command transaction: a failure below rolls the counter back, so there are no gaps (BR-C-04).
        var claimNumber = await claimNumbers.NextAsync(organisationId, now.Year, cancellationToken);

        var claim = Claim.Fnol(
            organisationId,
            claimNumber,
            policy?.ToReference(),
            new LossDetails(
                command.LossDate,
                command.LossDescription,
                command.LossLocation,
                command.CauseOfLossCode,
                command.EstimatedLossAmount is { } estimate ? new Money(estimate) : null,
                command.PoliceReportNumber),
            command.Parties.Select(p => new NewClaimParty(
                p.Role, PartyName.Create(p.PartyType, p.FirstName, p.LastName, p.CompanyName), ContactDetails.Create(p.Email, p.Phone), p.Notes)).ToList(),
            command.RiskObjects.Select(r => new NewRiskObject(r.AssetType, r.AssetDescription, r.DamageDescription, r.AssetReference, r.IsPrimary)).ToList(),
            command.Notes,
            actor,
            now);

        claim.RecordValidationResult(claimValidator.Evaluate(claim, policy, causeOfLoss, now), actor.UserId, now);
        if (claim.HasCriticalIssues)
        {
            // Decision Q-01: a claim is never created with Critical issues.
            throw new DomainException(claim.ValidationIssues.Where(i => i.IsCritical).Select(i => i.ToError()).ToList());
        }

        claims.Add(claim);

        IReadOnlyList<WarningDto> reserveWarnings = [];
        ReserveTransactionDto? initialReserve = null;
        if (command.InitialReserve is { } reserve)
        {
            var submission = reservingService.Submit(
                claim,
                [],
                reserve.Component,
                ReserveTransactionType.Add,
                reserve.Amount,
                string.IsNullOrWhiteSpace(reserve.ChangeReason) ? DefaultInitialReserveReason : reserve.ChangeReason,
                actor,
                now);

            reserveComponents.Add(submission.Component);
            reserveWarnings = submission.Warnings.Select(w => new WarningDto(w.RuleCode, w.Field, w.Message)).ToList();
            initialReserve = submission.Transaction.ToDto(submission.Component.Component, now);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new CreateClaimResult(
            claim.Id,
            claim.Number.Value,
            claim.Status,
            claim.ValidationIssues.Select(i => i.ToDto()).ToList(),
            reserveWarnings,
            initialReserve);
    }
}

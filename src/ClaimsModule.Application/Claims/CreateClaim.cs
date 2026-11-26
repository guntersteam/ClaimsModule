using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Common;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Claims.Services;
using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Policies;
using ClaimsModule.Domain.ReferenceData;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Reserves.Services;
using ClaimsModule.Domain.Shared;
using FluentValidation;

namespace ClaimsModule.Application.Claims;

public sealed record CreateClaimPartyDto(
    PartyRole Role,
    PartyType PartyType,
    string? FirstName,
    string? LastName,
    string? CompanyName,
    string? Email,
    string? Phone,
    string? Notes);

public sealed record CreateClaimRiskObjectDto(
    AssetType AssetType,
    string AssetDescription,
    string? DamageDescription,
    string? AssetReference,
    bool IsPrimary);

public sealed record InitialReserveDto(ReserveComponentType Component, decimal Amount, string? ChangeReason);

public sealed record WarningDto(string RuleCode, string Field, string Message);

// [S] §5 FNOL intake.
public sealed record CreateClaimCommand(
    Guid? PolicyId,
    DateTimeOffset LossDate,
    string LossDescription,
    string? LossLocation,
    string CauseOfLossCode,
    decimal? EstimatedLossAmount,
    string? PoliceReportNumber,
    IReadOnlyList<CreateClaimPartyDto> Parties,
    IReadOnlyList<CreateClaimRiskObjectDto> RiskObjects,
    InitialReserveDto? InitialReserve,
    string? Notes) : ICommand<CreateClaimResult>;

public sealed record CreateClaimResult(
    Guid ClaimId,
    string ClaimNumber,
    ClaimStatus Status,
    IReadOnlyList<ValidationIssueDto> ValidationIssues,
    IReadOnlyList<WarningDto> ReserveWarnings,
    ReserveTransactionDto? InitialReserve);

public sealed class CreateClaimCommandValidator : AbstractValidator<CreateClaimCommand>
{
    public CreateClaimCommandValidator(TimeProvider timeProvider, ICauseOfLossCodeRepository causeOfLossCodes, IPolicyRepository policies)
    {
        RuleFor(c => c.LossDate)
            .NotEmpty().WithMessage("Loss date is required.")
            .Must(date => date <= timeProvider.GetUtcNow()).WithMessage(ClaimRules.LossDateInFuture.Message);

        RuleFor(c => c.LossDescription)
            .Must(d => !string.IsNullOrWhiteSpace(d) && d.Trim().Length >= LossEvent.MinDescriptionLength)
            .WithMessage(ClaimRules.LossDescriptionTooShort.Message);

        RuleFor(c => c.CauseOfLossCode)
            .NotEmpty().WithMessage(ClaimRules.CauseOfLossInvalid.Message)
            .MaximumLength(LossEvent.MaxCauseOfLossCodeLength).WithMessage(ClaimRules.CauseOfLossInvalid.Message)
            .MustAsync(async (code, ct) => await causeOfLossCodes.GetByCodeAsync(code, ct) is { IsActive: true })
            .WithMessage(ClaimRules.CauseOfLossInvalid.Message);

        RuleFor(c => c.PolicyId!.Value)
            .MustAsync(async (id, ct) => await policies.GetByIdAsync(id, ct) is not null)
            .WithMessage("Policy not found.")
            .OverridePropertyName(nameof(CreateClaimCommand.PolicyId))
            .When(c => c.PolicyId.HasValue);

        RuleFor(c => c.LossLocation).MaximumLength(LossEvent.MaxLocationLength);
        RuleFor(c => c.PoliceReportNumber).MaximumLength(LossEvent.MaxPoliceReportNumberLength);
        RuleFor(c => c.EstimatedLossAmount)
            .GreaterThanOrEqualTo(0m).WithMessage("Estimated loss amount cannot be negative.")
            .PrecisionScale(19, 4, ignoreTrailingZeros: true);

        RuleFor(c => c.Parties)
            .NotNull()
            .Must(parties => parties is not null && parties.Any(p => p.Role == PartyRole.Claimant))
            .WithMessage(ClaimRules.ClaimantRequired.Message)
            .OverridePropertyName("ClaimParties");
        RuleForEach(c => c.Parties).SetValidator(new PartyInputValidator());

        RuleFor(c => c.RiskObjects).NotNull();
        RuleFor(c => c.RiskObjects)
            .Must(r => r.Count(x => x.IsPrimary) <= 1).WithMessage("Only one risk object can be marked as primary.")
            .When(c => c.RiskObjects is not null);
        RuleForEach(c => c.RiskObjects).ChildRules(r =>
        {
            r.RuleFor(x => x.AssetType).IsInEnum();
            r.RuleFor(x => x.AssetDescription).NotEmpty().MaximumLength(ClaimRiskObject.MaxAssetDescriptionLength);
            r.RuleFor(x => x.AssetReference).MaximumLength(ClaimRiskObject.MaxAssetReferenceLength);
        });

        When(c => c.InitialReserve is not null, () =>
        {
            RuleFor(c => c.InitialReserve!.Component).IsInEnum().WithMessage("Invalid reserve component type.");
            RuleFor(c => c.InitialReserve!.Amount)
                .GreaterThan(0m).WithMessage(ReserveRules.AmountMustBePositive)
                .PrecisionScale(19, 4, ignoreTrailingZeros: true);
            RuleFor(c => c.InitialReserve!.ChangeReason).MaximumLength(ReserveTransaction.MaxChangeReasonLength);
            RuleFor(c => c.PolicyId)
                .NotNull().WithMessage(ClaimRules.NoPolicyLinked.Message)
                .OverridePropertyName(nameof(CreateClaimCommand.InitialReserve));
        });
    }
}

public sealed class PartyInputValidator : AbstractValidator<CreateClaimPartyDto>
{
    public PartyInputValidator()
    {
        RuleFor(p => p.Role).IsInEnum();
        RuleFor(p => p.PartyType).IsInEnum();
        When(p => p.PartyType == PartyType.Person, () =>
        {
            RuleFor(p => p.FirstName).NotEmpty().MaximumLength(PartyName.MaxPersonNameLength);
            RuleFor(p => p.LastName).NotEmpty().MaximumLength(PartyName.MaxPersonNameLength);
        });
        When(p => p.PartyType == PartyType.Company, () =>
            RuleFor(p => p.CompanyName).NotEmpty().MaximumLength(PartyName.MaxCompanyNameLength));
        RuleFor(p => p.Email).EmailAddress().MaximumLength(ContactDetails.MaxEmailLength).When(p => !string.IsNullOrWhiteSpace(p.Email));
        RuleFor(p => p.Phone).MaximumLength(ContactDetails.MaxPhoneLength);
    }
}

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

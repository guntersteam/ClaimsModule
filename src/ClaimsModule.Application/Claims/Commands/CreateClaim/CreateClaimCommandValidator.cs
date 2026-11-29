using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Policies;
using ClaimsModule.Domain.ReferenceData;
using ClaimsModule.Domain.Reserves;
using FluentValidation;

namespace ClaimsModule.Application.Claims.Commands.CreateClaim;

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

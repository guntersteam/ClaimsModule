using ClaimsModule.Domain.Claims;
using FluentValidation;

namespace ClaimsModule.Application.Claims.Commands.ChangeClaimStatus;

public sealed class ChangeClaimStatusCommandValidator : AbstractValidator<ChangeClaimStatusCommand>
{
    public ChangeClaimStatusCommandValidator()
    {
        RuleFor(c => c.TargetStatus).IsInEnum();
        RuleFor(c => c.Reason).MaximumLength(Claim.MaxReasonLength);
    }
}

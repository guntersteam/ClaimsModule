using ClaimsModule.Domain.Reserves;
using FluentValidation;

namespace ClaimsModule.Application.Reserves.Commands.DecideReserveTransaction;

public sealed class DecideReserveTransactionCommandValidator : AbstractValidator<DecideReserveTransactionCommand>
{
    public DecideReserveTransactionCommandValidator()
    {
        RuleFor(c => c.Decision).IsInEnum();
        RuleFor(c => c.Reason)
            .NotEmpty().WithMessage("A rejection reason is required.")
            .MaximumLength(ReserveTransaction.MaxRejectionReasonLength)
            .OverridePropertyName("RejectionReason")
            .When(c => c.Decision == ReserveDecision.Reject);
    }
}

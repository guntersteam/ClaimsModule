using ClaimsModule.Domain.Reserves;
using FluentValidation;

namespace ClaimsModule.Application.Reserves.Commands.SubmitReserveTransaction;

public sealed class SubmitReserveTransactionCommandValidator : AbstractValidator<SubmitReserveTransactionCommand>
{
    public SubmitReserveTransactionCommandValidator()
    {
        RuleFor(c => c.Component).IsInEnum().WithMessage("Invalid reserve component type.");
        RuleFor(c => c.TransactionType).IsInEnum().WithMessage("Invalid reserve transaction type.");
        RuleFor(c => c.Amount)
            .NotNull().WithMessage(ReserveRules.AmountMustBePositive)
            .GreaterThan(0m).WithMessage(ReserveRules.AmountMustBePositive)
            .PrecisionScale(19, 4, ignoreTrailingZeros: true)
            .When(c => c.TransactionType != ReserveTransactionType.Reverse);
        RuleFor(c => c.Amount)
            .Null().WithMessage("A Reverse transaction must not specify an amount.")
            .When(c => c.TransactionType == ReserveTransactionType.Reverse);
        RuleFor(c => c.ChangeReason).NotEmpty().MaximumLength(ReserveTransaction.MaxChangeReasonLength);
    }
}

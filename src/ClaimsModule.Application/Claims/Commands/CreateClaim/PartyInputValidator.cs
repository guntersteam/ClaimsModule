using ClaimsModule.Domain.Claims;
using FluentValidation;

namespace ClaimsModule.Application.Claims.Commands.CreateClaim;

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
        RuleFor(p => p.Phone)
            .MaximumLength(ContactDetails.MaxPhoneLength)
            .Matches(ContactDetails.PhonePattern()).WithMessage("Phone number is not valid.")
            .When(p => !string.IsNullOrWhiteSpace(p.Phone));
    }
}

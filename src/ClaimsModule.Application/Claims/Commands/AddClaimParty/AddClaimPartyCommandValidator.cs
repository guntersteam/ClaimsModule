using ClaimsModule.Application.Claims.Commands.CreateClaim;
using FluentValidation;

namespace ClaimsModule.Application.Claims.Commands.AddClaimParty;

public sealed class AddClaimPartyCommandValidator : AbstractValidator<AddClaimPartyCommand>
{
    public AddClaimPartyCommandValidator() =>
        RuleFor(c => new CreateClaimPartyDto(c.Role, c.PartyType, c.FirstName, c.LastName, c.CompanyName, c.Email, c.Phone, c.Notes))
            .SetValidator(new PartyInputValidator())
            .OverridePropertyName("Party");
}

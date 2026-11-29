using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Claims.Dtos;
using ClaimsModule.Application.Claims.Mappings;
using ClaimsModule.Application.Common;
using ClaimsModule.Domain.Claims;

namespace ClaimsModule.Application.Claims.Commands.AddClaimParty;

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

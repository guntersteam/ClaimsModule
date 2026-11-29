using ClaimsModule.Application.Abstractions.Messaging;
using MediatR;

namespace ClaimsModule.Application.Claims.Commands.RemoveClaimParty;

public sealed record RemoveClaimPartyCommand(Guid ClaimId, Guid PartyId) : ICommand<Unit>;

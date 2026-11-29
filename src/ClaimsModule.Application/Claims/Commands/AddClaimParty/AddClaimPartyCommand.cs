using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Claims.Dtos;
using ClaimsModule.Domain.Claims;

namespace ClaimsModule.Application.Claims.Commands.AddClaimParty;

public sealed record AddClaimPartyCommand(
    Guid ClaimId,
    PartyRole Role,
    PartyType PartyType,
    string? FirstName,
    string? LastName,
    string? CompanyName,
    string? Email,
    string? Phone,
    string? Notes) : ICommand<PartyDto>;

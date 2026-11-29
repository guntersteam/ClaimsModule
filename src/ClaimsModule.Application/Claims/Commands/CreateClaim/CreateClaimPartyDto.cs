using ClaimsModule.Domain.Claims;

namespace ClaimsModule.Application.Claims.Commands.CreateClaim;

public sealed record CreateClaimPartyDto(
    PartyRole Role,
    PartyType PartyType,
    string? FirstName,
    string? LastName,
    string? CompanyName,
    string? Email,
    string? Phone,
    string? Notes);

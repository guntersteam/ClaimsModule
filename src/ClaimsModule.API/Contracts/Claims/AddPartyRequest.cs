using ClaimsModule.Domain.Claims;

namespace ClaimsModule.API.Contracts.Claims;

public sealed record AddPartyRequest(
    PartyRole Role,
    PartyType PartyType,
    string? FirstName,
    string? LastName,
    string? CompanyName,
    string? Email,
    string? Phone,
    string? Notes);

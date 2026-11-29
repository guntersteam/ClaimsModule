using ClaimsModule.Domain.Claims;

namespace ClaimsModule.Application.Claims.Dtos;

public sealed record PartyDto(
    Guid PartyId,
    PartyRole Role,
    PartyType PartyType,
    string? FirstName,
    string? LastName,
    string? CompanyName,
    string DisplayName,
    string? Email,
    string? Phone,
    string? Notes,
    bool IsActive);

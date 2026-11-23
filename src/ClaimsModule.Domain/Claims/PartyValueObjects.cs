namespace ClaimsModule.Domain.Claims;

public sealed record PolicyReference(Guid PolicyId, string PolicyNumber, string ClientName);

public sealed record PartyName(PartyType PartyType, string? FirstName, string? LastName, string? CompanyName);

public sealed record ContactDetails(string? Email, string? Phone);

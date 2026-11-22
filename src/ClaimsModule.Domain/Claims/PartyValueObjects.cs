namespace ClaimsModule.Domain.Claims;

/// <summary>Snapshot of the linked policy taken at link time (anti-corruption boundary with Policy Administration).</summary>
public sealed record PolicyReference(Guid PolicyId, string PolicyNumber, string ClientName);

/// <summary>Name of a party: a person (first and last name) or a company (company name).</summary>
public sealed record PartyName(PartyType PartyType, string? FirstName, string? LastName, string? CompanyName);

/// <summary>Optional contact details of a party.</summary>
public sealed record ContactDetails(string? Email, string? Phone);

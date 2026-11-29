namespace ClaimsModule.Domain.Claims;

public sealed record PolicyReference(Guid PolicyId, string PolicyNumber, string ClientName);

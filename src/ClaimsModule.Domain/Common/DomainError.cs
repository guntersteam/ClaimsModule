namespace ClaimsModule.Domain.Common;

public sealed record DomainError(string Code, string Field, string Message);

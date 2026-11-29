namespace ClaimsModule.Domain.Common;

public sealed class DomainAuthorizationException(string message) : Exception(message);

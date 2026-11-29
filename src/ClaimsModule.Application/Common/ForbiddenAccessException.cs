namespace ClaimsModule.Application.Common;

public sealed class ForbiddenAccessException(string message) : Exception(message);

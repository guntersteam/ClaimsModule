namespace ClaimsModule.Application.Abstractions;

public sealed record StoredResponse(string RequestHash, int StatusCode, string? ContentType, string? Body);

namespace ClaimsModule.API.Auth;

public sealed record IssuedToken(string AccessToken, DateTimeOffset ExpiresAt);

namespace ClaimsModule.API.Contracts.Auth;

public sealed record MockLoginResponse(string AccessToken, DateTimeOffset ExpiresAt, MockUserDto User);

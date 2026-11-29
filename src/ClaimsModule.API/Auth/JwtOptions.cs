namespace ClaimsModule.API.Auth;

public sealed class JwtOptions
{
    public const string SectionName = "Auth:Jwt";

    public string Issuer { get; init; } = "claims-module";

    public string Audience { get; init; } = "claims-module";

    public string SigningKey { get; init; } = string.Empty;

    public int TokenLifetimeMinutes { get; init; } = 60;
}

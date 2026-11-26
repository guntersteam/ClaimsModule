using System.Text;
using ClaimsModule.API.ExecutionContext;
using ClaimsModule.Application.Abstractions;
using ClaimsModule.Domain.Shared;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace ClaimsModule.API.Auth;

public sealed class JwtOptions
{
    public const string SectionName = "Auth:Jwt";

    public string Issuer { get; init; } = "claims-module";

    public string Audience { get; init; } = "claims-module";

    public string SigningKey { get; init; } = string.Empty;

    public int TokenLifetimeMinutes { get; init; } = 60;
}

public sealed class MockUserOptions
{
    public string Username { get; init; } = string.Empty;

    public Guid UserId { get; init; }

    public string DisplayName { get; init; } = string.Empty;

    public UserRole Role { get; init; }

    public Guid OrganisationId { get; init; }
}

public sealed class MockAuthOptions
{
    public const string SectionName = "Auth";

    // Decision Q-33: enabled by configuration (also in deployed review environments), not by the environment name.
    public bool MockLoginEnabled { get; init; }

    public IReadOnlyList<MockUserOptions> MockUsers { get; init; } = [];
}

public static class Policies
{
    public const string SupervisorOrManager = nameof(SupervisorOrManager);
    public const string Manager = nameof(Manager);
}

public static class RoleNames
{
    public static string Of(UserRole role) => role.ToString().ToLowerInvariant();
}

// Stand-in for a real user directory: the configured mock users (decision P3-7).
public sealed class ConfigurationUserDirectory(IOptions<MockAuthOptions> options) : IUserDirectory
{
    public Task<DirectoryUser?> FindAsync(Guid userId, CancellationToken cancellationToken = default) =>
        Task.FromResult(options.Value.MockUsers.Where(u => u.UserId == userId).Select(ToDirectoryUser).FirstOrDefault());

    public Task<IReadOnlyList<DirectoryUser>> ListAsync(Guid organisationId, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<DirectoryUser> users = options.Value.MockUsers.Where(u => u.OrganisationId == organisationId).Select(ToDirectoryUser).ToList();
        return Task.FromResult(users);
    }

    private static DirectoryUser ToDirectoryUser(MockUserOptions user) => new(user.UserId, user.DisplayName, user.Role, user.OrganisationId);
}

public sealed record IssuedToken(string AccessToken, DateTimeOffset ExpiresAt);

public sealed class TokenIssuer(IOptions<JwtOptions> options, TimeProvider timeProvider)
{
    public IssuedToken Issue(MockUserOptions user)
    {
        ArgumentNullException.ThrowIfNull(user);
        var settings = options.Value;
        var now = timeProvider.GetUtcNow();
        var expires = now.AddMinutes(settings.TokenLifetimeMinutes);

        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = settings.Issuer,
            Audience = settings.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expires.UtcDateTime,
            Claims = new Dictionary<string, object>
            {
                [ClaimsModuleClaimTypes.UserId] = user.UserId.ToString(),
                [ClaimsModuleClaimTypes.Name] = user.DisplayName,
                [ClaimsModuleClaimTypes.Role] = RoleNames.Of(user.Role),
                [ClaimsModuleClaimTypes.OrganisationId] = user.OrganisationId.ToString(),
            },
            SigningCredentials = new SigningCredentials(SigningKey(settings), SecurityAlgorithms.HmacSha256),
        });

        return new IssuedToken(token, expires);
    }

    public static SymmetricSecurityKey SigningKey(JwtOptions settings) => new(Encoding.UTF8.GetBytes(settings.SigningKey));
}

public static class AuthenticationSetup
{
    public static IServiceCollection AddClaimsAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var jwt = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
        if (Encoding.UTF8.GetByteCount(jwt.SigningKey) < 32)
        {
            throw new InvalidOperationException("Auth:Jwt:SigningKey must be configured (at least 32 bytes; use user-secrets locally and Key Vault in Azure).");
        }

        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<MockAuthOptions>(configuration.GetSection(MockAuthOptions.SectionName));
        services.AddSingleton<TokenIssuer>();
        services.AddSingleton<IUserDirectory, ConfigurationUserDirectory>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    IssuerSigningKey = TokenIssuer.SigningKey(jwt),
                    ValidateIssuerSigningKey = true,
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromMinutes(1),
                    NameClaimType = ClaimsModuleClaimTypes.Name,
                    RoleClaimType = ClaimsModuleClaimTypes.Role,
                };
            });

        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(Policies.SupervisorOrManager, p => p.RequireRole(RoleNames.Of(UserRole.Supervisor), RoleNames.Of(UserRole.Manager)))
            .AddPolicy(Policies.Manager, p => p.RequireRole(RoleNames.Of(UserRole.Manager)));

        return services;
    }
}

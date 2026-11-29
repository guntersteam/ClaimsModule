using System.Text;
using ClaimsModule.API.ExecutionContext;
using ClaimsModule.Application.Abstractions;
using ClaimsModule.Domain.Shared;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace ClaimsModule.API.Auth;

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

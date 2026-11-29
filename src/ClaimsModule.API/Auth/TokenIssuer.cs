using System.Text;
using ClaimsModule.API.ExecutionContext;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace ClaimsModule.API.Auth;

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

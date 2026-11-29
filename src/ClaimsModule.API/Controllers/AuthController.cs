using ClaimsModule.API.Auth;
using ClaimsModule.API.Contracts.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace ClaimsModule.API.Controllers;

// Decision Q-33: mock sign-in issuing real, signed, short-lived JWTs; available only when Auth:MockLoginEnabled.
[ApiController]
[Route("api/auth")]
[AllowAnonymous]
public sealed class AuthController(IOptions<MockAuthOptions> options, TokenIssuer tokenIssuer) : ControllerBase
{
    [HttpGet("mock-users")]
    public ActionResult<IReadOnlyList<MockUserDto>> MockUsers() =>
        options.Value.MockLoginEnabled ? Ok(options.Value.MockUsers.Select(ToDto).ToList()) : NotFound();

    [HttpPost("mock-login")]
    public ActionResult<MockLoginResponse> MockLogin(MockLoginRequest request)
    {
        if (!options.Value.MockLoginEnabled)
        {
            return NotFound();
        }

        var user = options.Value.MockUsers.FirstOrDefault(u => string.Equals(u.Username, request.Username, StringComparison.OrdinalIgnoreCase));
        if (user is null)
        {
            return Unauthorized();
        }

        var token = tokenIssuer.Issue(user);
        return Ok(new MockLoginResponse(token.AccessToken, token.ExpiresAt, ToDto(user)));
    }

    private static MockUserDto ToDto(MockUserOptions user) => new(user.Username, user.UserId, user.DisplayName, user.Role, user.OrganisationId);
}

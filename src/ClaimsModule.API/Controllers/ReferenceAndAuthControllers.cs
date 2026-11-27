using ClaimsModule.API.Auth;
using ClaimsModule.Application.ReferenceData;
using ClaimsModule.Domain.ReferenceData;
using ClaimsModule.Domain.Shared;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace ClaimsModule.API.Controllers;

[ApiController]
[Route("api/reference")]
public sealed class ReferenceDataController(ISender sender) : ControllerBase
{
    [HttpGet("cause-of-loss-codes")]
    public Task<IReadOnlyList<CauseOfLossCodeDto>> CauseOfLossCodes(PerilCategory? perilCategory, CancellationToken cancellationToken) =>
        sender.Send(new ListCauseOfLossCodesQuery(perilCategory), cancellationToken);

    [HttpGet("claim-statuses")]
    public Task<IReadOnlyList<ClaimStatusDto>> ClaimStatuses(CancellationToken cancellationToken) =>
        sender.Send(new ListClaimStatusesQuery(), cancellationToken);

    [HttpGet("reserve-authority-thresholds")]
    public Task<ReserveAuthorityThresholdsDto> ReserveAuthorityThresholds(CancellationToken cancellationToken) =>
        sender.Send(new GetReserveAuthorityThresholdsQuery(), cancellationToken);
}

[ApiController]
[Route("api/policies")]
public sealed class PoliciesController(ISender sender) : ControllerBase
{
    [HttpGet("search")]
    public Task<IReadOnlyList<PolicyDto>> Search([FromQuery] string? q, CancellationToken cancellationToken) =>
        sender.Send(new SearchPoliciesQuery(q ?? string.Empty), cancellationToken);
}

[ApiController]
[Route("api/users")]
public sealed class UsersController(ISender sender) : ControllerBase
{
    [HttpGet("handlers")]
    public Task<IReadOnlyList<HandlerDto>> Handlers(CancellationToken cancellationToken) =>
        sender.Send(new ListHandlersQuery(), cancellationToken);
}

public sealed record MockLoginRequest(string? Username);

public sealed record MockUserDto(string Username, Guid UserId, string DisplayName, UserRole Role, Guid OrganisationId);

public sealed record MockLoginResponse(string AccessToken, DateTimeOffset ExpiresAt, MockUserDto User);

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

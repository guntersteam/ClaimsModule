using System.Security.Claims;
using ClaimsModule.Application.Abstractions;
using ClaimsModule.Domain.Shared;
using Microsoft.Extensions.Options;

namespace ClaimsModule.API.ExecutionContext;

public sealed class HttpCurrentUser(
    IHttpContextAccessor httpContextAccessor,
    IHostEnvironment environment,
    IOptions<TenancyOptions> tenancy) : ICurrentUser
{
    private ClaimsPrincipal? Principal => httpContextAccessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    public bool IsSystem => false;

    public Guid? UserId => ParseGuid(Find(ClaimsModuleClaimTypes.UserId) ?? Find(ClaimTypes.NameIdentifier));

    public string? DisplayName => Find(ClaimsModuleClaimTypes.Name) ?? Principal?.Identity?.Name;

    public UserRole? Role =>
        Enum.TryParse<UserRole>(Find(ClaimsModuleClaimTypes.Role) ?? Find(ClaimTypes.Role), ignoreCase: true, out var role)
        && Enum.IsDefined(role)
            ? role
            : null;

    // Without an org claim there is no tenant: reads return nothing and writes fail. The configured default is
    // a development convenience only.
    public Guid? OrganisationId =>
        ParseGuid(Find(ClaimsModuleClaimTypes.OrganisationId))
        ?? (environment.IsDevelopment() ? tenancy.Value.DefaultOrganisationId : null);

    private string? Find(string claimType) => Principal?.FindFirst(claimType)?.Value;

    private static Guid? ParseGuid(string? value) =>
        Guid.TryParse(value, out var guid) && guid != Guid.Empty ? guid : null;
}

using ClaimsModule.Domain.Shared;

namespace ClaimsModule.API.Auth;

public static class RoleNames
{
    public static string Of(UserRole role) => role.ToString().ToLowerInvariant();
}

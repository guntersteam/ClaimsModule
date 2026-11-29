using ClaimsModule.Application.Abstractions;
using ClaimsModule.Domain.Shared;

namespace ClaimsModule.Application.Common;

public static class CurrentUserExtensions
{
    public static Actor RequireActor(this ICurrentUser user)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (!user.IsAuthenticated || user.UserId is not { } userId || user.Role is not { } role)
        {
            throw new ForbiddenAccessException("An authenticated user with a role is required.");
        }

        return new Actor(userId, role, user.DisplayName);
    }

    public static Guid RequireOrganisationId(this ICurrentUser user)
    {
        ArgumentNullException.ThrowIfNull(user);
        return user.OrganisationId is { } organisationId && organisationId != Guid.Empty
            ? organisationId
            : throw new ForbiddenAccessException("The caller is not associated with an organisation.");
    }
}

using ClaimsModule.Application.Abstractions;
using ClaimsModule.Domain.Shared;

namespace ClaimsModule.Application.Common;

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

public static class Paging
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    public static (int Page, int PageSize) Normalize(int? page, int? pageSize) =>
        (Math.Max(1, page ?? 1), Math.Clamp(pageSize ?? DefaultPageSize, 1, MaxPageSize));
}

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

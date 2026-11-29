using ClaimsModule.Domain.Shared;

namespace ClaimsModule.Application.Abstractions;

public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    bool IsSystem { get; }

    Guid? UserId { get; }

    string? DisplayName { get; }

    UserRole? Role { get; }

    Guid? OrganisationId { get; }
}

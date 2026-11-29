using ClaimsModule.Domain.Shared;

namespace ClaimsModule.API.Auth;

public sealed class MockUserOptions
{
    public string Username { get; init; } = string.Empty;

    public Guid UserId { get; init; }

    public string DisplayName { get; init; } = string.Empty;

    public UserRole Role { get; init; }

    public Guid OrganisationId { get; init; }
}

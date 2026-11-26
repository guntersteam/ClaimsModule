namespace ClaimsModule.Domain.Shared;

public enum UserRole
{
    Handler = 1,
    Supervisor = 2,
    Manager = 3,
}

public sealed record Actor
{
    public Actor(Guid userId, UserRole role, string? displayName = null)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("Actor user id must not be empty.", nameof(userId));
        }

        if (!Enum.IsDefined(role))
        {
            throw new ArgumentOutOfRangeException(nameof(role), role, "Unknown role.");
        }

        UserId = userId;
        Role = role;
        DisplayName = string.IsNullOrWhiteSpace(displayName) ? null : displayName.Trim();
    }

    public Guid UserId { get; }

    public UserRole Role { get; }

    public string? DisplayName { get; }

    public bool HasAtLeast(UserRole role) => Role >= role;
}

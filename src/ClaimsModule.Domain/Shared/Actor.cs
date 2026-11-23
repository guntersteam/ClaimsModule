namespace ClaimsModule.Domain.Shared;

public enum UserRole
{
    Handler = 1,
    Supervisor = 2,
    Manager = 3,
}

public sealed record Actor(Guid UserId, UserRole Role);

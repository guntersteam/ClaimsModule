namespace ClaimsModule.Domain.Shared;

/// <summary>Role codes from §3. The numeric order expresses the capability hierarchy (manager ⊃ supervisor ⊃ handler).</summary>
public enum UserRole
{
    Handler = 1,
    Supervisor = 2,
    Manager = 3,
}

/// <summary>The user performing an operation, passed to domain operations whose rules depend on who acts.</summary>
public sealed record Actor(Guid UserId, UserRole Role);

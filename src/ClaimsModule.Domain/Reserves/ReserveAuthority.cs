using ClaimsModule.Domain.Shared;

namespace ClaimsModule.Domain.Reserves;

public static class ReserveAuthority
{
    public static Money AutoApprovalLimit { get; } = new(10_000m);

    public static Money SupervisorLimit { get; } = new(100_000m);

    public static Money ManagerLimit { get; } = new(10_000_000m);

    public static Money AggregateClaimLimit { get; } = new(10_000_000m);

    public static AuthorityLevel RequiredFor(Money delta)
    {
        var amount = delta.Abs();
        if (amount <= AutoApprovalLimit)
        {
            return AuthorityLevel.Auto;
        }

        return amount <= SupervisorLimit ? AuthorityLevel.Supervisor : AuthorityLevel.Manager;
    }

    public static bool CanApprove(UserRole role, Money delta)
    {
        var amount = delta.Abs();
        return role switch
        {
            UserRole.Supervisor => amount <= SupervisorLimit,
            UserRole.Manager => amount <= ManagerLimit,
            _ => false,
        };
    }
}

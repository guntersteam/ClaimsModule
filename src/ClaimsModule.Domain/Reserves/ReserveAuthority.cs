using ClaimsModule.Domain.Claims;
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

public static class ReserveRules
{
    public static readonly ValidationFinding AggregateLimitExceeded =
        new("BR-R-05", ValidationSeverity.Warning, "ReserveAmount", "Total reserves will exceed $10,000,000. Manager override required.");

    public const string AmountMustBePositive = "Reserve amount must be greater than zero.";
    public const string NoApprovalAuthority = "Your role does not have authority to approve this reserve amount.";
    public const string SelfApprovalNotPermitted = "Self-approval is not permitted.";
}

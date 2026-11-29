using ClaimsModule.Domain.Claims;

namespace ClaimsModule.Domain.Reserves;

public static class ReserveRules
{
    public static readonly ValidationFinding AggregateLimitExceeded =
        new("BR-R-05", ValidationSeverity.Warning, "ReserveAmount", "Total reserves will exceed $10,000,000. Manager override required.");

    public const string AmountMustBePositive = "Reserve amount must be greater than zero.";
    public const string NoApprovalAuthority = "Your role does not have authority to approve this reserve amount.";
    public const string SelfApprovalNotPermitted = "Self-approval is not permitted.";
}

using ClaimsModule.Domain.Shared;

namespace ClaimsModule.Domain.Reserves;

public sealed record ReservePosition(
    bool HasAnyTransaction,
    bool HasPendingApproval,
    bool HasApprovedTransaction,
    bool HasNonZeroBalance,
    Money NetTotal)
{
    public static ReservePosition Empty { get; } = new(false, false, false, false, Money.Zero);

    public static ReservePosition For(Guid claimId, IEnumerable<ReserveComponent> components)
    {
        ArgumentNullException.ThrowIfNull(components);
        var list = components.ToList();

        if (list.Exists(c => c.ClaimId != claimId))
        {
            throw new ArgumentException("All reserve components must belong to the claim.", nameof(components));
        }

        return new ReservePosition(
            list.Exists(c => c.Transactions.Count > 0),
            list.Exists(c => c.HasPendingApproval),
            list.Exists(c => c.HasEffectiveTransaction),
            list.Exists(c => !c.CurrentAmount.IsZero),
            Money.Sum(list.Select(c => c.CurrentAmount)));
    }
}

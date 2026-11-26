using System.Collections.Frozen;
using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Claims;

public static class ClaimStatusTransitions
{
    private static readonly FrozenDictionary<ClaimStatus, ClaimStatus[]> Allowed = new Dictionary<ClaimStatus, ClaimStatus[]>
    {
        [ClaimStatus.Draft] = [ClaimStatus.Open],
        [ClaimStatus.Open] = [ClaimStatus.UnderInvestigation, ClaimStatus.PendingPayment, ClaimStatus.Closed, ClaimStatus.Withdrawn],
        [ClaimStatus.UnderInvestigation] = [ClaimStatus.Open, ClaimStatus.PendingPayment, ClaimStatus.Closed, ClaimStatus.Withdrawn],
        [ClaimStatus.PendingPayment] = [ClaimStatus.Closed],
        [ClaimStatus.Closed] = [ClaimStatus.Reopened],
        [ClaimStatus.Reopened] = [ClaimStatus.Open],
        [ClaimStatus.Withdrawn] = [],
    }.ToFrozenDictionary();

    public static IReadOnlyList<ClaimStatus> From(ClaimStatus status) =>
        Allowed.TryGetValue(status, out var next) ? next : [];

    public static bool IsAllowed(ClaimStatus from, ClaimStatus to) => From(from).Contains(to);

    public static IReadOnlyDictionary<ClaimStatus, IReadOnlyList<ClaimStatus>> All() =>
        Enum.GetValues<ClaimStatus>().ToDictionary(s => s, From);
}

public sealed class ClaimStatusTransitionException(ClaimStatus from, ClaimStatus to)
    : DomainException("BR-ST-01", "StatusTransition", $"Transition from {from} to {to} is not permitted.")
{
    public ClaimStatus From { get; } = from;

    public ClaimStatus To { get; } = to;

    public IReadOnlyList<ClaimStatus> ValidNextStatuses { get; } = ClaimStatusTransitions.From(from);
}

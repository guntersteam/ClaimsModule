using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Claims;

public sealed class ClaimStatusTransitionException(ClaimStatus from, ClaimStatus to)
    : DomainException("BR-ST-01", "StatusTransition", $"Transition from {from} to {to} is not permitted.")
{
    public ClaimStatus From { get; } = from;

    public ClaimStatus To { get; } = to;

    public IReadOnlyList<ClaimStatus> ValidNextStatuses { get; } = ClaimStatusTransitions.From(from);
}

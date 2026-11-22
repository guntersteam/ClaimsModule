using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Shared;

namespace ClaimsModule.Domain.Reserves;

/// <summary>
/// Reserve component aggregate root (§9.5): one per (claim, component type). Owns the append-only transaction history
/// and derives the balance from it (§6.6). Claim-wide rules (aggregate limit, claim status, linked policy) are
/// coordinated by the reserving domain service.
/// </summary>
public sealed class ReserveComponent : AggregateRoot
{
    private readonly List<ReserveTransaction> _transactions = [];

    private ReserveComponent()
    {
    }

    public Guid ClaimId { get; private set; }

    public Guid OrganisationId { get; private set; }

    public ReserveComponentType Component { get; private set; }

    /// <summary>Σ of effective deltas (decision Q-11).</summary>
    public Money CurrentAmount { get; private set; }

    public ReserveComponentStatus Status { get; private set; }

    public string? Notes { get; private set; }

    public IReadOnlyCollection<ReserveTransaction> Transactions => _transactions.AsReadOnly();
}

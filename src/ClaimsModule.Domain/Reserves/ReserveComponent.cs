using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Shared;

namespace ClaimsModule.Domain.Reserves;

public sealed class ReserveComponent : AggregateRoot
{
    private readonly List<ReserveTransaction> _transactions = [];

    private ReserveComponent()
    {
    }

    public Guid ClaimId { get; private set; }

    public Guid OrganisationId { get; private set; }

    public ReserveComponentType Component { get; private set; }

    public Money CurrentAmount { get; private set; }

    public ReserveComponentStatus Status { get; private set; }

    public string? Notes { get; private set; }

    public IReadOnlyCollection<ReserveTransaction> Transactions => _transactions.AsReadOnly();
}

namespace ClaimsModule.Domain.Reserves;

public interface IReserveComponentRepository
{
    /// <summary>All components of a claim with their transactions (needed for the claim-wide rules).</summary>
    Task<IReadOnlyList<ReserveComponent>> ListByClaimAsync(Guid claimId, CancellationToken cancellationToken = default);

    Task<ReserveComponent?> GetByTransactionIdAsync(Guid transactionId, CancellationToken cancellationToken = default);

    void Add(ReserveComponent component);
}

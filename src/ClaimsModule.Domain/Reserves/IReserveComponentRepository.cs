namespace ClaimsModule.Domain.Reserves;

public interface IReserveComponentRepository
{
    Task<IReadOnlyList<ReserveComponent>> ListByClaimAsync(Guid claimId, CancellationToken cancellationToken = default);

    Task<ReserveComponent?> GetByTransactionIdAsync(Guid transactionId, CancellationToken cancellationToken = default);

    void Add(ReserveComponent component);
}

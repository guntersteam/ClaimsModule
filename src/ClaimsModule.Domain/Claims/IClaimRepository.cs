namespace ClaimsModule.Domain.Claims;

public interface IClaimRepository
{
    Task<Claim?> GetByIdAsync(Guid claimId, CancellationToken cancellationToken = default);

    void Add(Claim claim);
}

namespace ClaimsModule.Domain.Claims;

public interface IClaimRepository
{
    /// <summary>Loads the full aggregate: loss event, parties, risk objects and validation issues.</summary>
    Task<Claim?> GetByIdAsync(Guid claimId, CancellationToken cancellationToken = default);

    void Add(Claim claim);
}

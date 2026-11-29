namespace ClaimsModule.Domain.ReferenceData;

public interface ICauseOfLossCodeRepository
{
    Task<CauseOfLossCode?> GetByCodeAsync(string code, CancellationToken cancellationToken = default);
}

namespace ClaimsModule.Domain.Policies;

public interface IPolicyRepository
{
    Task<Policy?> GetByIdAsync(Guid policyId, CancellationToken cancellationToken = default);
}

using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Policies;

public enum PolicyStatus
{
    Active,
    Expired,
    Cancelled,
}

public sealed record PolicyPeriod(DateOnly EffectiveDate, DateOnly ExpirationDate);

public sealed class Policy : AggregateRoot
{
    private Policy()
    {
    }

    public Guid OrganisationId { get; private set; }

    public string PolicyNumber { get; private set; } = string.Empty;

    public string ClientName { get; private set; } = string.Empty;

    public PolicyPeriod Period { get; private set; } = null!;

    public PolicyStatus Status { get; private set; }

    public IReadOnlyList<string> CoverageTypes { get; private set; } = [];
}

public interface IPolicyRepository
{
    Task<Policy?> GetByIdAsync(Guid policyId, CancellationToken cancellationToken = default);
}

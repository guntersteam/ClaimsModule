using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Policies;

public sealed class Policy : AggregateRoot
{
    private Policy()
    {
    }

    private Policy(
        Guid id,
        Guid organisationId,
        string policyNumber,
        string clientName,
        PolicyPeriod period,
        PolicyStatus status,
        IReadOnlyList<string> coverageTypes)
        : base(id)
    {
        OrganisationId = organisationId;
        PolicyNumber = policyNumber;
        ClientName = clientName;
        Period = period;
        Status = status;
        CoverageTypes = [.. coverageTypes];
    }

    public Guid OrganisationId { get; private set; }

    public string PolicyNumber { get; private set; } = string.Empty;

    public string ClientName { get; private set; } = string.Empty;

    public PolicyPeriod Period { get; private set; } = null!;

    public PolicyStatus Status { get; private set; }

    public IReadOnlyList<string> CoverageTypes { get; private set; } = [];

    public static Policy Register(
        Guid id,
        Guid organisationId,
        string policyNumber,
        string clientName,
        PolicyPeriod period,
        PolicyStatus status,
        IReadOnlyList<string> coverageTypes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(policyNumber);
        ArgumentException.ThrowIfNullOrWhiteSpace(clientName);
        ArgumentNullException.ThrowIfNull(period);
        ArgumentNullException.ThrowIfNull(coverageTypes);

        return new Policy(id, organisationId, policyNumber.Trim(), clientName.Trim(), period, status, coverageTypes);
    }

    public PolicyReference ToReference() => new(Id, PolicyNumber, ClientName);
}

using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Claims;

public sealed class Claim : AggregateRoot
{
    private readonly List<ClaimParty> _parties = [];
    private readonly List<ClaimRiskObject> _riskObjects = [];
    private readonly List<ValidationIssue> _validationIssues = [];

    private Claim()
    {
    }

    public Guid OrganisationId { get; private set; }

    public ClaimNumber Number { get; private set; } = null!;

    public ClaimStatus Status { get; private set; }

    public PolicyReference? Policy { get; private set; }

    public ClaimSeverity? Severity { get; private set; }

    public DateTimeOffset ReportedDate { get; private set; }

    public Guid? AssignedHandlerId { get; private set; }

    public bool ReserveLimitOverride { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    public string? ClosureReason { get; private set; }

    public string? Notes { get; private set; }

    public LossEvent LossEvent { get; private set; } = null!;

    public IReadOnlyCollection<ClaimParty> Parties => _parties.AsReadOnly();

    public IReadOnlyCollection<ClaimRiskObject> RiskObjects => _riskObjects.AsReadOnly();

    public IReadOnlyCollection<ValidationIssue> ValidationIssues => _validationIssues.AsReadOnly();
}

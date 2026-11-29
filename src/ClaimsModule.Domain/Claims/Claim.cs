using ClaimsModule.Domain.Claims.Events;
using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Shared;

namespace ClaimsModule.Domain.Claims;

public sealed class Claim : AggregateRoot
{
    public const int MaxReasonLength = 500;
    public const int MaxHandlerNameLength = 255;

    private static readonly ClaimStatus[] LockedStatuses = [ClaimStatus.Closed, ClaimStatus.Withdrawn];

    private static readonly ClaimStatus[] ReserveActivityStatuses =
        [ClaimStatus.Draft, ClaimStatus.Open, ClaimStatus.UnderInvestigation, ClaimStatus.PendingPayment];

    private readonly List<ClaimParty> _parties = [];
    private readonly List<ClaimRiskObject> _riskObjects = [];
    private readonly List<ValidationIssue> _validationIssues = [];

    private Claim()
    {
    }

    private Claim(Guid id, Guid organisationId, ClaimNumber number, DateTimeOffset reportedDate)
        : base(id)
    {
        if (organisationId == Guid.Empty)
        {
            throw new ArgumentException("Organisation id must not be empty.", nameof(organisationId));
        }

        OrganisationId = organisationId;
        Number = number;
        ReportedDate = reportedDate;
        Status = ClaimStatus.Draft;
    }

    public Guid OrganisationId { get; private set; }

    public ClaimNumber Number { get; private set; } = null!;

    public ClaimStatus Status { get; private set; }

    public PolicyReference? Policy { get; private set; }

    public ClaimSeverity? Severity { get; private set; }

    public DateTimeOffset ReportedDate { get; private set; }

    public Guid? AssignedHandlerId { get; private set; }

    public string? AssignedHandlerName { get; private set; }

    public bool ReserveLimitOverride { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    public string? ClosureReason { get; private set; }

    public string? Notes { get; private set; }

    public LossEvent LossEvent { get; private set; } = null!;

    public IReadOnlyCollection<ClaimParty> Parties => _parties.AsReadOnly();

    public IReadOnlyCollection<ClaimRiskObject> RiskObjects => _riskObjects.AsReadOnly();

    public IReadOnlyCollection<ValidationIssue> ValidationIssues => _validationIssues.AsReadOnly();

    public bool HasActiveClaimant => _parties.Exists(p => p.IsActiveClaimant);

    public bool HasCriticalIssues => _validationIssues.Exists(i => i.IsCritical);

    public IReadOnlyList<ClaimStatus> ValidNextStatuses => ClaimStatusTransitions.From(Status);

    public static Claim Fnol(
        Guid organisationId,
        ClaimNumber number,
        PolicyReference? policy,
        LossDetails loss,
        IReadOnlyCollection<NewClaimParty> parties,
        IReadOnlyCollection<NewRiskObject> riskObjects,
        string? notes,
        Actor reportedBy,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(number);
        ArgumentNullException.ThrowIfNull(loss);
        ArgumentNullException.ThrowIfNull(parties);
        ArgumentNullException.ThrowIfNull(riskObjects);
        ArgumentNullException.ThrowIfNull(reportedBy);

        var errors = LossEvent.Validate(loss, now);
        if (!parties.Any(p => p.Role == PartyRole.Claimant))
        {
            errors.Add(ClaimRules.ClaimantRequired.ToError());
        }

        if (riskObjects.Count(r => r.IsPrimary) > 1)
        {
            errors.Add(new DomainError("RISK_OBJECT_PRIMARY", "RiskObjects", "Only one risk object can be marked as primary."));
        }

        if (errors.Count > 0)
        {
            throw new DomainException(errors);
        }

        var claim = new Claim(SequentialGuid.NewGuid(), organisationId, number, now)
        {
            Policy = policy,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };

        claim.LossEvent = new LossEvent(claim.Id, organisationId, loss, reportDate: now);
        claim._parties.AddRange(parties.Select(p => new ClaimParty(claim.Id, organisationId, p)));
        claim._riskObjects.AddRange(riskObjects.Select(r => new ClaimRiskObject(claim.Id, organisationId, r)));

        claim.Raise(new ClaimCreated(
            claim.Id,
            organisationId,
            reportedBy.UserId,
            now,
            number.Value,
            policy?.PolicyId,
            claim.LossEvent.CauseOfLossCode,
            claim.LossEvent.LossDate,
            claim._parties.Count,
            claim._riskObjects.Count));

        return claim;
    }

    // Keeps an issue (identity and acknowledgement) while the same rule fires for the same inputs; a finding whose
    // inputs changed becomes a new, unacknowledged issue and is announced again.
    public void RecordValidationResult(IReadOnlyCollection<ValidationFinding> findings, Guid? actorUserId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(findings);

        var next = new List<ValidationIssue>();
        var raised = new List<ValidationIssue>();
        foreach (var finding in findings.DistinctBy(f => (f.RuleCode, f.Field)))
        {
            var existing = _validationIssues.Find(i => i.Matches(finding));
            if (existing is not null)
            {
                next.Add(existing);
                continue;
            }

            var issue = ValidationIssue.From(finding);
            next.Add(issue);
            raised.Add(issue);
        }

        if (raised.Count == 0 && next.Count == _validationIssues.Count)
        {
            return;
        }

        _validationIssues.Clear();
        _validationIssues.AddRange(next);
        MarkChanged();

        foreach (var issue in raised)
        {
            Raise(new ValidationIssueRaised(Id, OrganisationId, actorUserId, now, issue.IssueId, issue.RuleCode, issue.Severity, issue.Field, issue.Message));
        }
    }

    public void AcknowledgeIssue(Guid issueId, Actor actor, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(actor);
        EnsureEditable();

        var issue = _validationIssues.Find(i => i.IssueId == issueId)
            ?? throw new DomainEntityNotFoundException(nameof(ValidationIssue), issueId);

        if (issue.IsCritical)
        {
            throw new DomainException("ISSUE_NOT_ACKNOWLEDGEABLE", "ValidationIssue", "Only warnings can be acknowledged; critical issues must be resolved.");
        }

        if (issue.IsAcknowledged)
        {
            return;
        }

        issue.Acknowledge(actor.UserId, now);
        MarkChanged();
        Raise(new ValidationIssueAcknowledged(Id, OrganisationId, actor.UserId, now, issue.IssueId, issue.RuleCode, issue.Message));
    }

    public void Open(Actor actor, IReadOnlyCollection<ValidationFinding> findings, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(actor);
        EnsureTransitionAllowed(ClaimStatus.Open);
        RecordValidationResult(findings, actor.UserId, now);

        var errors = _validationIssues.Where(i => i.IsCritical).Select(i => i.ToError()).ToList();
        if (!HasActiveClaimant && !errors.Exists(e => e.Code == ClaimRules.ClaimantRequired.RuleCode))
        {
            errors.Add(ClaimRules.ClaimantRequired.ToError());
        }

        errors.AddRange(_validationIssues
            .Where(i => !i.IsCritical && !i.IsAcknowledged && ClaimRules.RequiresAcknowledgementToOpen(i.RuleCode))
            .Select(i => new DomainError(i.RuleCode, i.Field, $"{i.Message} Acknowledge the warning before opening the claim.")));

        if (errors.Count > 0)
        {
            throw new DomainException(errors);
        }

        if (AssignedHandlerId is null)
        {
            ApplyHandler(actor.UserId, actor.DisplayName ?? actor.UserId.ToString(), actor, now);
        }

        ChangeStatus(ClaimStatus.Open, actor, reason: null, now);
    }

    public void StartInvestigation(Actor actor, DateTimeOffset now)
    {
        EnsureTransitionAllowed(ClaimStatus.UnderInvestigation);
        ChangeStatus(ClaimStatus.UnderInvestigation, actor, reason: null, now);
    }

    public void RevertToOpen(Actor actor, DateTimeOffset now)
    {
        if (Status != ClaimStatus.UnderInvestigation)
        {
            throw new ClaimStatusTransitionException(Status, ClaimStatus.Open);
        }

        ChangeStatus(ClaimStatus.Open, actor, reason: null, now);
    }

    public void MoveToPendingPayment(Actor actor, ReservePosition reserves, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(reserves);
        EnsureTransitionAllowed(ClaimStatus.PendingPayment);

        if (!reserves.HasApprovedTransaction)
        {
            throw new DomainException(
                "PENDING_PAYMENT_RESERVE",
                "StatusTransition",
                "Claim cannot move to PendingPayment — at least one approved reserve is required.");
        }

        ChangeStatus(ClaimStatus.PendingPayment, actor, reason: null, now);
    }

    public void Close(
        Actor actor,
        ReservePosition reserves,
        IReadOnlyCollection<ValidationFinding> findings,
        string? closureReason,
        bool acknowledgeOpenReserves,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(reserves);
        EnsureTransitionAllowed(ClaimStatus.Closed);
        RecordValidationResult(findings, actor.UserId, now);

        var errors = new List<DomainError>();
        if (reserves.HasPendingApproval)
        {
            errors.Add(ClosureCondition("CC-01", "no reserve transactions pending approval"));
        }

        if (HasCriticalIssues)
        {
            errors.Add(ClosureCondition("CC-02", "no unresolved Critical validation issues"));
        }

        if (!HasActiveClaimant)
        {
            errors.Add(ClosureCondition("CC-03", "at least one active Claimant party"));
        }

        if (reserves.HasNonZeroBalance && !acknowledgeOpenReserves)
        {
            errors.Add(ClosureCondition("CC-04", "explicit confirmation of closure with open reserve balances"));
        }

        var reason = RequireReason(closureReason, "A closure reason is required.", errors);
        if (errors.Count > 0)
        {
            throw new DomainException(errors);
        }

        ClosedAt = now;
        ClosureReason = reason;
        ChangeStatus(ClaimStatus.Closed, actor, reason, now);
        Raise(new ClaimClosed(Id, OrganisationId, actor.UserId, now, reason!, acknowledgeOpenReserves && reserves.HasNonZeroBalance));
    }

    public void Withdraw(Actor actor, ReservePosition reserves, string? reason, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(reserves);
        EnsureTransitionAllowed(ClaimStatus.Withdrawn);

        var errors = new List<DomainError>();
        if (reserves.HasPendingApproval)
        {
            errors.Add(new DomainError("WITHDRAW_PENDING_RESERVES", "StatusTransition", "Claim cannot be withdrawn while reserve transactions are pending approval."));
        }

        var withdrawalReason = RequireReason(reason, "A withdrawal reason is required.", errors);
        if (errors.Count > 0)
        {
            throw new DomainException(errors);
        }

        ChangeStatus(ClaimStatus.Withdrawn, actor, withdrawalReason, now);
    }

    public void Reopen(Actor actor, string? reason, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(actor);
        EnsureTransitionAllowed(ClaimStatus.Reopened);

        var errors = new List<DomainError>();
        if (!actor.HasAtLeast(UserRole.Supervisor))
        {
            errors.Add(new DomainError("BR-ST-04", "StatusTransition", "Reopening a claim requires the Supervisor or Manager role."));
        }

        var reopenReason = RequireReason(reason, "A reopen reason is required.", errors);
        if (errors.Count > 0)
        {
            throw new DomainException(errors);
        }

        ClosedAt = null;
        ClosureReason = null;
        ChangeStatus(ClaimStatus.Reopened, actor, reopenReason, now);
        Raise(new ClaimReopened(Id, OrganisationId, actor.UserId, now, reopenReason!));
        ChangeStatus(ClaimStatus.Open, actor, reopenReason, now);
    }

    public ClaimParty AddParty(NewClaimParty party, Actor actor, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(actor);
        EnsureEditable();

        var added = new ClaimParty(Id, OrganisationId, party);
        _parties.Add(added);
        Raise(new ClaimPartyAdded(Id, OrganisationId, actor.UserId, now, added.Id, added.Role, added.Name.DisplayName));
        return added;
    }

    public void RemoveParty(Guid partyId, Actor actor, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(actor);
        EnsureEditable();

        var party = _parties.Find(p => p.Id == partyId) ?? throw new DomainEntityNotFoundException(nameof(ClaimParty), partyId);
        if (!party.IsActive)
        {
            return;
        }

        if (party.IsActiveClaimant && _parties.Count(p => p.IsActiveClaimant) == 1)
        {
            throw new DomainException("BR-P-01", "ClaimParties", "The last active Claimant cannot be removed from the claim.");
        }

        party.Deactivate();
        Raise(new ClaimPartyRemoved(Id, OrganisationId, actor.UserId, now, party.Id, party.Role, party.Name.DisplayName));
    }

    public void AssignHandler(Guid handlerId, string handlerName, Actor actor, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(actor);
        if (!actor.HasAtLeast(UserRole.Supervisor))
        {
            throw new DomainAuthorizationException("Only a Supervisor or Manager can assign the claim handler.");
        }

        EnsureEditable();
        if (handlerId == Guid.Empty)
        {
            throw new DomainException("HANDLER_REQUIRED", "HandlerId", "A handler is required.");
        }

        var name = handlerName?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > MaxHandlerNameLength)
        {
            throw new DomainException("HANDLER_NAME", "HandlerId", "The handler must have a display name of at most 255 characters.");
        }

        if (AssignedHandlerId == handlerId)
        {
            return;
        }

        ApplyHandler(handlerId, name, actor, now);
    }

    // Relinking an existing policy is limited to the assigned handler or a Supervisor/Manager, and only while the
    // claim has no reserve transactions in any status. The caller re-runs validation afterwards.
    public void LinkPolicy(PolicyReference policy, Actor actor, ReservePosition reserves, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(reserves);
        EnsureEditable();

        if (Policy?.PolicyId == policy.PolicyId)
        {
            return;
        }

        if (Policy is not null && AssignedHandlerId != actor.UserId && !actor.HasAtLeast(UserRole.Supervisor))
        {
            throw new DomainAuthorizationException("Only the assigned handler or a Supervisor/Manager can change the linked policy.");
        }

        if (reserves.HasAnyTransaction)
        {
            throw new DomainException("POLICY_LINK_RESERVES", "PolicyId", "The policy cannot be changed once reserve transactions exist on the claim.");
        }

        var previous = Policy;
        Policy = policy;
        Raise(new ClaimPolicyLinked(Id, OrganisationId, actor.UserId, now, previous, policy));
    }

    public void UpdateNotes(string? notes, Actor actor, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(actor);
        EnsureEditable();

        var normalized = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        if (normalized == Notes)
        {
            return;
        }

        var previous = Notes;
        Notes = normalized;
        Raise(new ClaimNotesUpdated(Id, OrganisationId, actor.UserId, now, previous, normalized));
    }

    public void GrantReserveLimitOverride(Actor actor, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(actor);
        if (actor.Role != UserRole.Manager)
        {
            throw new DomainAuthorizationException("Only a Manager can override the aggregate reserve limit.");
        }

        EnsureEditable();
        if (ReserveLimitOverride)
        {
            return;
        }

        ReserveLimitOverride = true;
        Raise(new ReserveLimitOverrideGranted(Id, OrganisationId, actor.UserId, now));
    }

    public void RecordActivity() => MarkChanged();

    public void EnsureAcceptsReserveActivity()
    {
        if (!ReserveActivityStatuses.Contains(Status))
        {
            throw new DomainException("RESERVE_CLAIM_STATUS", "Reserve", $"Reserves cannot be changed while the claim is {Status}.");
        }

        if (Policy is null)
        {
            throw new DomainException(ClaimRules.NoPolicyLinked.RuleCode, ClaimRules.NoPolicyLinked.Field, ClaimRules.NoPolicyLinked.Message);
        }
    }

    private static DomainError ClosureCondition(string code, string condition) =>
        new(code, "StatusTransition", $"Claim cannot be closed — {condition} is not satisfied.");

    private static string? RequireReason(string? reason, string message, List<DomainError> errors)
    {
        var trimmed = reason?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            errors.Add(new DomainError("REASON_REQUIRED", "Reason", message));
            return null;
        }

        if (trimmed.Length > MaxReasonLength)
        {
            errors.Add(new DomainError("REASON_LENGTH", "Reason", $"Reason must be at most {MaxReasonLength} characters."));
        }

        return trimmed;
    }

    private void ApplyHandler(Guid handlerId, string handlerName, Actor actor, DateTimeOffset now)
    {
        var previousId = AssignedHandlerId;
        var previousName = AssignedHandlerName;
        AssignedHandlerId = handlerId;
        AssignedHandlerName = handlerName;
        Raise(new ClaimHandlerAssigned(Id, OrganisationId, actor.UserId, now, previousId, previousName, handlerId, handlerName));
    }

    private void EnsureTransitionAllowed(ClaimStatus target)
    {
        if (!ClaimStatusTransitions.IsAllowed(Status, target))
        {
            throw new ClaimStatusTransitionException(Status, target);
        }
    }

    private void EnsureEditable()
    {
        if (LockedStatuses.Contains(Status))
        {
            throw new DomainException("CLAIM_LOCKED", "Status", $"A {Status} claim cannot be modified.");
        }
    }

    private void ChangeStatus(ClaimStatus target, Actor actor, string? reason, DateTimeOffset now)
    {
        var from = Status;
        Status = target;
        Raise(new ClaimStatusChanged(Id, OrganisationId, actor.UserId, now, from, target, reason, AssignedHandlerId));
    }
}

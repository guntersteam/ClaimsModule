using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Claims.Events;
using ClaimsModule.Domain.Claims.Services;
using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.ReferenceData;
using static ClaimsModule.Domain.UnitTests.TestData;

namespace ClaimsModule.Domain.UnitTests;

public class ClaimTests
{
    private readonly ClaimValidator _validator = new();

    [Fact]
    public void Fnol_creates_draft_claim_and_raises_ClaimCreated()
    {
        var claim = DraftClaim();

        Assert.Equal(ClaimStatus.Draft, claim.Status);
        Assert.Equal("CLM-2026-0000001", claim.Number.Value);
        Assert.Equal(Policy.ToReference(), claim.Policy);
        Assert.Equal(Now, claim.ReportedDate);
        Assert.Single(claim.DomainEvents.OfType<ClaimCreated>());
    }

    [Fact]
    public void Fnol_rejects_all_critical_rules_at_once()
    {
        var ex = Assert.Throws<DomainException>(() => Claim.Fnol(
            OrganisationId, ClaimNumber.Create(2026, 1), null, Loss(lossDate: Now.AddDays(1), description: "too short"),
            [Witness()], [Vehicle(), Vehicle()], null, Handler, Now));

        Assert.Equal(["BR-C-01", "BR-C-07", "BR-C-03", "RISK_OBJECT_PRIMARY"], ex.Errors.Select(e => e.Code));
    }

    [Fact]
    public void Validator_reports_warnings_for_missing_policy_and_risk_objects()
    {
        var claim = DraftClaim(withPolicy: false, riskObjects: []);

        var findings = _validator.Evaluate(claim, null, Fire, Now);

        Assert.Equal(["BR-C-06", "FNOL-W-01"], findings.Select(i => i.RuleCode));
    }

    [Fact]
    public void Validator_reports_loss_date_outside_policy_period_and_inactive_cause()
    {
        var claim = DraftClaim(ExpiredPolicy);
        var inactive = CauseOfLossCode.Create(Guid.NewGuid(), "COL-FIRE", "Fire", PerilCategory.Property, false, 1);

        var findings = _validator.Evaluate(claim, ExpiredPolicy, inactive, Now);

        Assert.Contains(findings, i => i.RuleCode == "BR-C-02" && i.Severity == ValidationSeverity.Warning && i.InputFingerprint is not null);
        Assert.Contains(findings, i => i.RuleCode == "BR-C-05" && i.IsCritical);
    }

    [Fact]
    public void Recording_validation_result_keeps_identity_and_raises_event_only_for_new_issues()
    {
        var claim = DraftClaim(withPolicy: false);
        claim.DequeueDomainEvents();

        claim.RecordValidationResult([ClaimRules.NoPolicyLinked], Handler.UserId, Now);
        var issueId = Assert.Single(claim.ValidationIssues).IssueId;
        claim.RecordValidationResult([ClaimRules.NoPolicyLinked], Handler.UserId, Now);

        Assert.Single(claim.DomainEvents.OfType<ValidationIssueRaised>());
        Assert.Equal(issueId, Assert.Single(claim.ValidationIssues).IssueId);
    }

    [Fact]
    public void Open_auto_assigns_acting_user_when_no_handler_is_assigned()
    {
        var claim = DraftClaim();

        claim.Open(Supervisor, [ClaimRules.NoRiskObjects], Now);

        Assert.Equal(ClaimStatus.Open, claim.Status);
        Assert.Equal((Supervisor.UserId, "Sam Supervisor"), (claim.AssignedHandlerId!.Value, claim.AssignedHandlerName));
        Assert.Single(claim.DomainEvents.OfType<ClaimHandlerAssigned>());
        var changed = Assert.Single(claim.DomainEvents.OfType<ClaimStatusChanged>());
        Assert.Equal((ClaimStatus.Draft, ClaimStatus.Open), (changed.From, changed.To));
    }

    [Fact]
    public void Open_keeps_an_explicitly_assigned_handler()
    {
        var claim = DraftClaim();
        claim.AssignHandler(OtherHandler.UserId, "Oscar Other", Supervisor, Now);

        claim.Open(Handler, [], Now);

        Assert.Equal(OtherHandler.UserId, claim.AssignedHandlerId);
    }

    [Fact]
    public void Open_is_blocked_by_critical_issues_but_not_by_ordinary_warnings()
    {
        var claim = DraftClaim();

        var ex = Assert.Throws<DomainException>(() => claim.Open(Handler, [ClaimRules.CauseOfLossInvalid, ClaimRules.NoRiskObjects], Now));

        Assert.Equal("BR-C-05", Assert.Single(ex.Errors).Code);
        Assert.Equal(ClaimStatus.Draft, claim.Status);
    }

    [Fact]
    public void Loss_date_outside_policy_period_must_be_acknowledged_before_open()
    {
        var claim = DraftClaim(ExpiredPolicy);
        var findings = _validator.Evaluate(claim, ExpiredPolicy, Fire, Now);
        claim.RecordValidationResult(findings, Handler.UserId, Now);

        Assert.Equal("BR-C-02", Assert.Single(Assert.Throws<DomainException>(() => claim.Open(Handler, findings, Now)).Errors).Code);

        var warning = claim.ValidationIssues.Single(i => i.RuleCode == "BR-C-02");
        claim.AcknowledgeIssue(warning.IssueId, Handler, Now);
        claim.Open(Handler, findings, Now);

        Assert.Equal(ClaimStatus.Open, claim.Status);
        Assert.Single(claim.DomainEvents.OfType<ValidationIssueAcknowledged>());
    }

    [Fact]
    public void Acknowledgement_is_reset_when_the_linked_policy_changes()
    {
        var claim = DraftClaim(ExpiredPolicy);
        claim.RecordValidationResult(_validator.Evaluate(claim, ExpiredPolicy, Fire, Now), Handler.UserId, Now);
        var first = claim.ValidationIssues.Single(i => i.RuleCode == "BR-C-02");
        claim.AcknowledgeIssue(first.IssueId, Handler, Now);

        var otherExpired = Policies.Policy.Register(Guid.NewGuid(), OrganisationId, "POL-X", "X", ExpiredPolicy.Period, Policies.PolicyStatus.Expired, []);
        claim.LinkPolicy(otherExpired.ToReference(), Supervisor, Position(), Now);
        claim.DequeueDomainEvents();
        claim.RecordValidationResult(_validator.Evaluate(claim, otherExpired, Fire, Now), Handler.UserId, Now);

        var second = claim.ValidationIssues.Single(i => i.RuleCode == "BR-C-02");
        Assert.NotEqual(first.IssueId, second.IssueId);
        Assert.False(second.IsAcknowledged);
        Assert.Single(claim.DomainEvents.OfType<ValidationIssueRaised>());
    }

    [Fact]
    public void Critical_issues_cannot_be_acknowledged()
    {
        var claim = DraftClaim();
        claim.RecordValidationResult([ClaimRules.CauseOfLossInvalid], Handler.UserId, Now);

        var ex = Assert.Throws<DomainException>(() => claim.AcknowledgeIssue(claim.ValidationIssues.Single().IssueId, Handler, Now));

        Assert.Equal("ISSUE_NOT_ACKNOWLEDGEABLE", ex.Code);
    }

    [Fact]
    public void Invalid_transition_reports_valid_next_statuses()
    {
        var claim = DraftClaim();

        var ex = Assert.Throws<ClaimStatusTransitionException>(() => claim.StartInvestigation(Handler, Now));

        Assert.Equal("Transition from Draft to UnderInvestigation is not permitted.", ex.Message);
        Assert.Equal([ClaimStatus.Open], ex.ValidNextStatuses);
    }

    [Fact]
    public void Close_reports_every_failed_closure_condition()
    {
        var claim = OpenClaim();

        var ex = Assert.Throws<DomainException>(() =>
            claim.Close(Handler, Position(pending: true, approved: true, nonZero: true), [ClaimRules.CauseOfLossInvalid], closureReason: null, acknowledgeOpenReserves: false, Now));

        Assert.Equal(["CC-01", "CC-02", "CC-04", "REASON_REQUIRED"], ex.Errors.Select(e => e.Code));
        Assert.Equal(ClaimStatus.Open, claim.Status);
    }

    [Fact]
    public void Close_with_open_reserves_requires_acknowledgement()
    {
        var claim = OpenClaim();

        claim.Close(Handler, Position(approved: true, nonZero: true, net: 500m), [], "Settled outside the system", acknowledgeOpenReserves: true, Now);

        Assert.Equal(ClaimStatus.Closed, claim.Status);
        Assert.Equal(Now, claim.ClosedAt);
        Assert.True(Assert.Single(claim.DomainEvents.OfType<ClaimClosed>()).AcknowledgedOpenReserves);
    }

    [Fact]
    public void Reopen_requires_supervisor_and_goes_straight_to_open()
    {
        var claim = OpenClaim();
        claim.Close(Handler, Position(), [], "Done", false, Now);

        Assert.Throws<DomainException>(() => claim.Reopen(Handler, "New evidence", Now));
        claim.Reopen(Supervisor, "New evidence", Now);

        Assert.Equal(ClaimStatus.Open, claim.Status);
        Assert.Null(claim.ClosedAt);
        Assert.Equal(
            [(ClaimStatus.Open, ClaimStatus.Closed), (ClaimStatus.Closed, ClaimStatus.Reopened), (ClaimStatus.Reopened, ClaimStatus.Open)],
            claim.DomainEvents.OfType<ClaimStatusChanged>().Select(e => (e.From, e.To)));
    }

    [Fact]
    public void Pending_payment_requires_an_approved_reserve()
    {
        var claim = OpenClaim();

        Assert.Throws<DomainException>(() => claim.MoveToPendingPayment(Handler, Position(), Now));
        claim.MoveToPendingPayment(Handler, Position(approved: true, nonZero: true, net: 100m), Now);

        Assert.Equal(ClaimStatus.PendingPayment, claim.Status);
    }

    [Fact]
    public void Withdraw_requires_reason_and_no_pending_reserves()
    {
        var claim = OpenClaim();

        var ex = Assert.Throws<DomainException>(() => claim.Withdraw(Handler, Position(pending: true), " ", Now));
        Assert.Equal(["WITHDRAW_PENDING_RESERVES", "REASON_REQUIRED"], ex.Errors.Select(e => e.Code));

        claim.Withdraw(Handler, Position(), "Claimant withdrew", Now);
        Assert.Equal(ClaimStatus.Withdrawn, claim.Status);
    }

    [Fact]
    public void Last_active_claimant_cannot_be_removed()
    {
        var claim = DraftClaim(parties: [Claimant(), Witness()]);
        var claimant = claim.Parties.Single(p => p.Role == PartyRole.Claimant);

        Assert.Equal("BR-P-01", Assert.Throws<DomainException>(() => claim.RemoveParty(claimant.Id, Handler, Now)).Code);

        var second = claim.AddParty(Claimant(), Handler, Now);
        claim.RemoveParty(claimant.Id, Handler, Now);

        Assert.False(claimant.IsActive);
        Assert.True(second.IsActive);
        Assert.Single(claim.DomainEvents.OfType<ClaimPartyRemoved>());
    }

    [Fact]
    public void Closed_claims_reject_changes()
    {
        var claim = OpenClaim();
        claim.Close(Handler, Position(), [], "Done", false, Now);

        Assert.Equal("CLAIM_LOCKED", Assert.Throws<DomainException>(() => claim.AddParty(Witness(), Handler, Now)).Code);
        Assert.Equal("CLAIM_LOCKED", Assert.Throws<DomainException>(() => claim.UpdateNotes("x", Handler, Now)).Code);
    }

    [Fact]
    public void Only_supervisors_and_managers_assign_handlers()
    {
        var claim = DraftClaim();

        Assert.Throws<DomainAuthorizationException>(() => claim.AssignHandler(OtherHandler.UserId, "Oscar Other", Handler, Now));
        claim.AssignHandler(OtherHandler.UserId, "Oscar Other", Manager, Now);

        var assigned = Assert.Single(claim.DomainEvents.OfType<ClaimHandlerAssigned>());
        Assert.Equal((null, OtherHandler.UserId), (assigned.PreviousHandlerId, assigned.HandlerId));
    }

    [Fact]
    public void Policy_can_be_linked_first_by_anyone_but_relinked_only_by_the_handler_or_supervisor_and_never_with_reserves()
    {
        var claim = DraftClaim(withPolicy: false);
        claim.LinkPolicy(Policy.ToReference(), OtherHandler, Position(), Now);
        Assert.Equal(Policy.ToReference(), claim.Policy);

        Assert.Throws<DomainAuthorizationException>(() => claim.LinkPolicy(ExpiredPolicy.ToReference(), OtherHandler, Position(), Now));
        Assert.Equal("POLICY_LINK_RESERVES", Assert.Throws<DomainException>(() => claim.LinkPolicy(ExpiredPolicy.ToReference(), Supervisor, Position(any: true), Now)).Code);

        claim.LinkPolicy(ExpiredPolicy.ToReference(), Supervisor, Position(), Now);
        var linked = claim.DomainEvents.OfType<ClaimPolicyLinked>().Last();
        Assert.Equal((Policy.ToReference(), ExpiredPolicy.ToReference()), (linked.PreviousPolicy, linked.Policy));
    }

    [Fact]
    public void Notes_updates_are_recorded_with_old_and_new_values()
    {
        var claim = DraftClaim();

        claim.UpdateNotes("  First  ", Handler, Now);
        claim.UpdateNotes("First", Handler, Now);

        var updated = Assert.Single(claim.DomainEvents.OfType<ClaimNotesUpdated>());
        Assert.Equal((null, "First"), (updated.PreviousNotes, updated.Notes));
    }

    [Fact]
    public void Only_a_manager_can_override_the_aggregate_limit()
    {
        var claim = OpenClaim();

        Assert.Throws<DomainAuthorizationException>(() => claim.GrantReserveLimitOverride(Supervisor, Now));
        claim.GrantReserveLimitOverride(Manager, Now);
        claim.GrantReserveLimitOverride(Manager, Now);

        Assert.True(claim.ReserveLimitOverride);
        Assert.Single(claim.DomainEvents.OfType<ReserveLimitOverrideGranted>());
    }
}

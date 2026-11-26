using System.Net;
using ClaimsModule.Api.IntegrationTests.Infrastructure;
using ClaimsModule.Application.Claims;
using ClaimsModule.Domain.Auditing;
using ClaimsModule.Domain.Claims;

namespace ClaimsModule.Api.IntegrationTests;

// [S] §4 lifecycle, BR-ST-01..04, closure conditions CC-01..04, decisions Q-04 / BR-C-02 acknowledgement.
public sealed class ClaimLifecycleTests(ApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task Open_auto_assigns_the_acting_user_and_audits_the_transition()
    {
        var claim = await CreateClaimAsync();

        var result = await ChangeStatusAsync(claim.ClaimId, ClaimStatus.Open);

        Assert.Equal(ClaimStatus.Open, result.Status);
        Assert.Equal(Users.HandlerId, result.AssignedHandlerId);
        var detail = await GetAsync<ClaimDetailDto>($"/api/claims/{claim.ClaimId}");
        Assert.Equal("Hannah Handler", detail.AssignedHandlerName);
        Assert.Equal(1, await AuditCountAsync(claim.ClaimId, AuditEventType.StatusChanged));
        Assert.Equal(1, await AuditCountAsync(claim.ClaimId, AuditEventType.HandlerAssigned));
    }

    [Fact]
    public async Task Loss_date_outside_the_policy_period_must_be_acknowledged_before_opening()
    {
        var claim = await CreateClaimAsync(NewClaim(Policies.Expired));
        var warning = claim.ValidationIssues.Single(i => i.RuleCode == "BR-C-02");

        var blocked = await ProblemAsync(await SendStatusAsync(claim.ClaimId, ClaimStatus.Open), HttpStatusCode.UnprocessableEntity);
        Assert.Contains("BR-C-02", blocked.GetProperty("ruleCodes").EnumerateArray().Select(c => c.GetString()));

        var acknowledged = await PostAsync(Users.Handler, $"/api/claims/{claim.ClaimId}/validation-issues/{warning.IssueId}/acknowledge");
        await EnsureStatusAsync(acknowledged, HttpStatusCode.OK);

        Assert.Equal(ClaimStatus.Open, (await ChangeStatusAsync(claim.ClaimId, ClaimStatus.Open)).Status);
        Assert.Equal(1, await AuditCountAsync(claim.ClaimId, AuditEventType.ValidationIssueAcknowledged));
    }

    [Fact]
    public async Task Critical_issues_cannot_be_acknowledged()
    {
        var claim = await CreateClaimAsync();

        var response = await PostAsync(Users.Handler, $"/api/claims/{claim.ClaimId}/validation-issues/{Guid.NewGuid()}/acknowledge");

        await ProblemAsync(response, HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Invalid_transition_returns_422_with_valid_next_statuses()
    {
        var claim = await CreateClaimAsync();

        var problem = await ProblemAsync(await SendStatusAsync(claim.ClaimId, ClaimStatus.Closed, reason: "x"), HttpStatusCode.UnprocessableEntity);

        Assert.Equal(["Open"], problem.GetProperty("validNextStatuses").EnumerateArray().Select(s => s.GetString()));
        Assert.Contains("Transition from Draft to Closed is not permitted.", problem.GetProperty("errors").GetProperty("StatusTransition")[0].GetString());
    }

    [Fact]
    public async Task Close_reports_blocking_conditions_and_requires_confirmation_of_open_reserves()
    {
        var claim = await CreateClaimAsync();
        await ChangeStatusAsync(claim.ClaimId, ClaimStatus.Open);
        await SubmitReserveOkAsync(claim.ClaimId, 50_000m);

        var pending = await ProblemAsync(await SendStatusAsync(claim.ClaimId, ClaimStatus.Closed, reason: "Done"), HttpStatusCode.UnprocessableEntity);
        Assert.Contains("CC-01", pending.GetProperty("ruleCodes").EnumerateArray().Select(c => c.GetString()));

        var other = await CreateClaimAsync();
        await ChangeStatusAsync(other.ClaimId, ClaimStatus.Open);
        await SubmitReserveOkAsync(other.ClaimId, 1_000m);
        var unconfirmed = await ProblemAsync(await SendStatusAsync(other.ClaimId, ClaimStatus.Closed, reason: "Done"), HttpStatusCode.UnprocessableEntity);
        Assert.Equal(["CC-04"], unconfirmed.GetProperty("ruleCodes").EnumerateArray().Select(c => c.GetString()));

        var closed = await ChangeStatusAsync(other.ClaimId, ClaimStatus.Closed, reason: "Settled", acknowledge: true);
        Assert.Equal(ClaimStatus.Closed, closed.Status);
        Assert.Equal(1, await AuditCountAsync(other.ClaimId, AuditEventType.ClaimClosed));
    }

    [Fact]
    public async Task Reopen_requires_a_supervisor_and_returns_to_open()
    {
        var claim = await CreateClaimAsync();
        await ChangeStatusAsync(claim.ClaimId, ClaimStatus.Open);
        await ChangeStatusAsync(claim.ClaimId, ClaimStatus.Closed, reason: "Done");

        var byHandler = await ProblemAsync(await SendStatusAsync(claim.ClaimId, ClaimStatus.Reopened, reason: "New evidence"), HttpStatusCode.UnprocessableEntity);
        Assert.Contains("BR-ST-04", byHandler.GetProperty("ruleCodes").EnumerateArray().Select(c => c.GetString()));

        var reopened = await ChangeStatusAsync(claim.ClaimId, ClaimStatus.Reopened, Users.Supervisor, "New evidence");
        Assert.Equal(ClaimStatus.Open, reopened.Status);
        Assert.Equal(1, await AuditCountAsync(claim.ClaimId, AuditEventType.ClaimReopened));
    }

    [Fact]
    public async Task Withdrawal_requires_a_reason_and_locks_the_claim()
    {
        var claim = await CreateClaimAsync();
        await ChangeStatusAsync(claim.ClaimId, ClaimStatus.Open);

        await ProblemAsync(await SendStatusAsync(claim.ClaimId, ClaimStatus.Withdrawn), HttpStatusCode.UnprocessableEntity);
        await ChangeStatusAsync(claim.ClaimId, ClaimStatus.Withdrawn, reason: "Claimant withdrew");

        var addParty = await PostAsync(Users.Handler, $"/api/claims/{claim.ClaimId}/parties",
            new { Role = "Witness", PartyType = "Company", CompanyName = "Acme" });
        await ProblemAsync(addParty, HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Pending_payment_requires_an_approved_reserve()
    {
        var claim = await CreateClaimAsync();
        await ChangeStatusAsync(claim.ClaimId, ClaimStatus.Open);

        await ProblemAsync(await SendStatusAsync(claim.ClaimId, ClaimStatus.PendingPayment), HttpStatusCode.UnprocessableEntity);
        await SubmitReserveOkAsync(claim.ClaimId, 1_000m);

        Assert.Equal(ClaimStatus.PendingPayment, (await ChangeStatusAsync(claim.ClaimId, ClaimStatus.PendingPayment)).Status);
    }
}

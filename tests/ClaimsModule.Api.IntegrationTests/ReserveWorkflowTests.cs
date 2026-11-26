using System.Net;
using System.Net.Http.Json;
using ClaimsModule.API.Controllers;
using ClaimsModule.Api.IntegrationTests.Infrastructure;
using ClaimsModule.Application.Claims;
using ClaimsModule.Application.Reserves;
using ClaimsModule.Domain.Auditing;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Infrastructure.BackgroundJobs;

namespace ClaimsModule.Api.IntegrationTests;

// [S] §6 reserves, authority BR-R-02/03, rejection BR-R-04, aggregate limit BR-R-05, §10.2.
public sealed class ReserveWorkflowTests(ApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task Small_reserve_is_auto_approved_and_handed_to_the_gl_job()
    {
        var claim = await CreateClaimAsync();

        var transaction = await SubmitReserveOkAsync(claim.ClaimId, 10_000m);

        Assert.Equal((ApprovalStatus.AutoApproved, 10_000m), (transaction.ApprovalStatus, transaction.NewBalance!.Value));
        Assert.Contains(Factory.Jobs.Of<PostGlReserveChangeJob>(), j => (Guid)j.Args[2] == transaction.ReserveTransactionId);
        Assert.Equal(1, await AuditCountAsync(claim.ClaimId, AuditEventType.ReserveAutoApproved));
    }

    [Fact]
    public async Task Large_reserve_waits_for_approval_without_a_gl_job()
    {
        var claim = await CreateClaimAsync();

        var transaction = await SubmitReserveOkAsync(claim.ClaimId, 50_000m);
        var reserves = await GetAsync<ClaimReservesDto>($"/api/claims/{claim.ClaimId}/reserves");

        Assert.Equal((ApprovalStatus.PendingApproval, AuthorityLevel.Supervisor), (transaction.ApprovalStatus, transaction.RequiredAuthority));
        Assert.DoesNotContain(Factory.Jobs.Of<PostGlReserveChangeJob>(), j => (Guid)j.Args[2] == transaction.ReserveTransactionId);
        var summary = Assert.Single(reserves.Components);
        Assert.Equal((0m, 50_000m), (summary.CurrentBalance, summary.PendingAmount));
    }

    [Fact]
    public async Task Approval_enforces_role_authority_and_no_self_approval()
    {
        var claim = await CreateClaimAsync();
        var large = await SubmitReserveOkAsync(claim.ClaimId, 150_000m, Users.Supervisor);
        var url = $"/api/claims/{claim.ClaimId}/reserves/{large.ReserveTransactionId}/approve";

        Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(Users.Handler, url)).StatusCode);
        Assert.Equal("Self-approval is not permitted.",
            (await ProblemAsync(await PostAsync(Users.Supervisor, url), HttpStatusCode.UnprocessableEntity)).GetProperty("errors").GetProperty("ReserveApproval")[0].GetString());

        var other = await CreateClaimAsync();
        var supervisorLimit = await SubmitReserveOkAsync(other.ClaimId, 150_000m);
        var tooLarge = await PostAsync(Users.Supervisor, $"/api/claims/{other.ClaimId}/reserves/{supervisorLimit.ReserveTransactionId}/approve");
        Assert.Equal("Your role does not have authority to approve this reserve amount.",
            (await ProblemAsync(tooLarge, HttpStatusCode.UnprocessableEntity)).GetProperty("errors").GetProperty("ReserveApproval")[0].GetString());

        var approved = await PostAsync(Users.Manager, url);
        await EnsureStatusAsync(approved, HttpStatusCode.OK);
        Assert.Equal(ApprovalStatus.Approved, (await approved.Content.ReadFromJsonAsync<ReserveTransactionDto>(ApiFactory.Json))!.ApprovalStatus);
        Assert.Contains(Factory.Jobs.Of<PostGlReserveChangeJob>(), j => (Guid)j.Args[2] == large.ReserveTransactionId);
    }

    [Fact]
    public async Task Rejection_needs_a_reason_and_retraction_belongs_to_the_submitter()
    {
        var claim = await CreateClaimAsync();
        var first = await SubmitReserveOkAsync(claim.ClaimId, 50_000m);
        var second = await SubmitReserveOkAsync(claim.ClaimId, 60_000m);

        await ProblemAsync(await PostAsync(Users.Supervisor, $"/api/claims/{claim.ClaimId}/reserves/{first.ReserveTransactionId}/reject", new RejectReserveRequest(null)), HttpStatusCode.UnprocessableEntity);
        await EnsureStatusAsync(await PostAsync(Users.Supervisor, $"/api/claims/{claim.ClaimId}/reserves/{first.ReserveTransactionId}/reject", new RejectReserveRequest("Too high")), HttpStatusCode.OK);

        Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(Users.OtherHandler, $"/api/claims/{claim.ClaimId}/reserves/{second.ReserveTransactionId}/retract")).StatusCode);
        await EnsureStatusAsync(await PostAsync(Users.Handler, $"/api/claims/{claim.ClaimId}/reserves/{second.ReserveTransactionId}/retract"), HttpStatusCode.OK);

        var history = (await GetAsync<ClaimReservesDto>($"/api/claims/{claim.ClaimId}/reserves")).Transactions;
        Assert.Equal(ApprovalStatus.Rejected, history.Single(t => t.ReserveTransactionId == first.ReserveTransactionId).ApprovalStatus);
        Assert.Equal(ApprovalStatus.Cancelled, history.Single(t => t.ReserveTransactionId == second.ReserveTransactionId).ApprovalStatus);
        Assert.Equal(1, await AuditCountAsync(claim.ClaimId, AuditEventType.ReserveRejected));
        Assert.Equal(1, await AuditCountAsync(claim.ClaimId, AuditEventType.ReserveRetracted));
    }

    [Fact]
    public async Task Aggregate_limit_forces_approval_until_a_manager_overrides()
    {
        var claim = await CreateClaimAsync();
        var big = await SubmitReserveOkAsync(claim.ClaimId, 9_998_000m);
        await EnsureStatusAsync(await PostAsync(Users.Manager, $"/api/claims/{claim.ClaimId}/reserves/{big.ReserveTransactionId}/approve"), HttpStatusCode.OK);

        var response = await SubmitReserveAsync(claim.ClaimId, 5_000m, component: ReserveComponentType.Expense);
        await EnsureStatusAsync(response, HttpStatusCode.Created);
        var small = (await response.Content.ReadFromJsonAsync<ReserveTransactionResult>(ApiFactory.Json))!;
        Assert.Equal(ApprovalStatus.PendingApproval, small.Transaction.ApprovalStatus);
        Assert.Equal("BR-R-05", Assert.Single(small.Warnings).RuleCode);

        var approveUrl = $"/api/claims/{claim.ClaimId}/reserves/{small.Transaction.ReserveTransactionId}/approve";
        await ProblemAsync(await PostAsync(Users.Supervisor, approveUrl), HttpStatusCode.UnprocessableEntity);

        await EnsureStatusAsync(await (await Factory.ClientForAsync(Users.Manager)).PutAsync($"/api/claims/{claim.ClaimId}/reserve-limit-override", null), HttpStatusCode.NoContent);
        await EnsureStatusAsync(await PostAsync(Users.Supervisor, approveUrl), HttpStatusCode.OK);
    }

    [Fact]
    public async Task Adjust_and_reverse_follow_the_approved_semantics()
    {
        var claim = await CreateClaimAsync();
        await SubmitReserveOkAsync(claim.ClaimId, 5_000m);

        var adjust = await SubmitReserveAsync(claim.ClaimId, 2_000m, type: ReserveTransactionType.Adjust);
        await EnsureStatusAsync(adjust, HttpStatusCode.Created);
        Assert.Equal(-3_000m, (await adjust.Content.ReadFromJsonAsync<ReserveTransactionResult>(ApiFactory.Json))!.Transaction.Amount);

        var reverseWithAmount = await SubmitReserveAsync(claim.ClaimId, 1m, type: ReserveTransactionType.Reverse);
        await ProblemAsync(reverseWithAmount, HttpStatusCode.UnprocessableEntity);

        var reverse = await SubmitReserveAsync(claim.ClaimId, null, type: ReserveTransactionType.Reverse);
        await EnsureStatusAsync(reverse, HttpStatusCode.Created);
        Assert.Equal(0m, (await GetAsync<ClaimReservesDto>($"/api/claims/{claim.ClaimId}/reserves")).NetTotal);
    }

    [Fact]
    public async Task Reserves_are_blocked_without_a_linked_policy()
    {
        var claim = await CreateClaimAsync(NewClaim(policyId: null));

        var problem = await ProblemAsync(await SubmitReserveAsync(claim.ClaimId, 100m), HttpStatusCode.UnprocessableEntity);

        Assert.Contains("BR-C-06", problem.GetProperty("ruleCodes").EnumerateArray().Select(c => c.GetString()));
    }

    [Fact]
    public async Task Concurrent_approvals_of_the_same_transaction_apply_once()
    {
        var claim = await CreateClaimAsync();
        var pending = await SubmitReserveOkAsync(claim.ClaimId, 50_000m);
        var url = $"/api/claims/{claim.ClaimId}/reserves/{pending.ReserveTransactionId}/approve";

        var responses = await Task.WhenAll(PostAsync(Users.Supervisor, url), PostAsync(Users.Manager, url), PostAsync(Users.Supervisor, url));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.All(responses.Where(r => r.StatusCode != HttpStatusCode.OK), r => Assert.Contains(r.StatusCode, new[] { HttpStatusCode.Conflict, HttpStatusCode.UnprocessableEntity }));
        Assert.Equal(1, await AuditCountAsync(claim.ClaimId, AuditEventType.ReserveApproved));
        Assert.Single(Factory.Jobs.Of<PostGlReserveChangeJob>(), j => (Guid)j.Args[2] == pending.ReserveTransactionId);
    }
}

using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using ClaimsModule.Api.IntegrationTests.Infrastructure;
using ClaimsModule.Application.Claims.Commands.CreateClaim;
using ClaimsModule.Application.Claims.Dtos;
using ClaimsModule.Application.Common;
using ClaimsModule.Domain.Auditing;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Infrastructure.BackgroundJobs;

namespace ClaimsModule.Api.IntegrationTests;

public sealed partial class ClaimIntakeTests(ApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task Fnol_creates_a_draft_claim_with_number_warnings_and_audit()
    {
        var created = await CreateClaimAsync(NewClaim(policyId: null));

        Assert.Equal(ClaimStatus.Draft, created.Status);
        Assert.Matches(ClaimNumberPattern(), created.ClaimNumber);
        Assert.Contains(created.ValidationIssues, i => i.RuleCode == "BR-C-06" && i.Severity == ValidationSeverity.Warning);
        Assert.Equal(1, await AuditCountAsync(created.ClaimId, AuditEventType.ClaimCreated));
        Assert.Equal(1, await AuditCountAsync(created.ClaimId, AuditEventType.ValidationIssueAdded));
    }

    [Fact]
    public async Task Claim_numbers_are_sequential_per_organisation()
    {
        var first = await CreateClaimAsync();
        var second = await CreateClaimAsync();

        Assert.Equal(SequenceOf(first.ClaimNumber) + 1, SequenceOf(second.ClaimNumber));
    }

    [Fact]
    public async Task Every_critical_rule_rejects_the_request_with_the_spec_error_body()
    {
        var client = await Factory.ClientForAsync(Users.Handler);
        var response = await client.PostAsJsonAsync(
            "/api/claims",
            NewClaim(Policies.Active, lossDate: DateTimeOffset.UtcNow.AddDays(1), description: "too short", withClaimant: false, causeOfLossCode: "COL-NOPE"),
            ApiFactory.Json);

        var problem = await ProblemAsync(response, HttpStatusCode.UnprocessableEntity);
        Assert.Equal("ValidationError", problem.GetProperty("type").GetString());
        Assert.Equal(422, problem.GetProperty("status").GetInt32());
        Assert.Equal(["CauseOfLossCode", "ClaimParties", "LossDate", "LossDescription"], ErrorKeys(problem).Order());
        Assert.Equal("Loss date cannot be in the future.", problem.GetProperty("errors").GetProperty("LossDate")[0].GetString());
    }

    [Fact]
    public async Task Initial_reserve_requires_a_linked_policy()
    {
        var client = await Factory.ClientForAsync(Users.Handler);
        var response = await client.PostAsJsonAsync(
            "/api/claims", NewClaim(policyId: null, initialReserve: new InitialReserveDto(ReserveComponentType.Indemnity, 5_000m, null)), ApiFactory.Json);

        var problem = await ProblemAsync(response, HttpStatusCode.UnprocessableEntity);
        Assert.Contains("InitialReserve", ErrorKeys(problem));
    }

    [Fact]
    public async Task Auto_approved_initial_reserve_enqueues_gl_posting_with_the_request_correlation_id()
    {
        var correlationId = Guid.NewGuid();
        var client = await Factory.ClientForAsync(Users.Handler);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/claims")
        {
            Content = JsonContent.Create(NewClaim(Policies.Active, initialReserve: new InitialReserveDto(ReserveComponentType.Indemnity, 5_000m, null)), options: ApiFactory.Json),
        };
        request.Headers.Add("X-Correlation-ID", correlationId.ToString());

        var response = await client.SendAsync(request);
        await EnsureStatusAsync(response, HttpStatusCode.Created);
        var created = (await response.Content.ReadFromJsonAsync<CreateClaimResult>(ApiFactory.Json))!;

        Assert.Equal(correlationId.ToString(), response.Headers.GetValues("X-Correlation-ID").Single());
        Assert.Equal(ApprovalStatus.AutoApproved, created.InitialReserve!.ApprovalStatus);
        var job = Factory.Jobs.Of<PostGlReserveChangeJob>().Single(j => (Guid)j.Args[2] == created.InitialReserve.ReserveTransactionId);
        Assert.Equal((ApiFactory.DefaultOrganisationId, correlationId), ((Guid)job.Args[0], (Guid)job.Args[1]));
        Assert.Equal(correlationId, await Factory.ScalarAsync<Guid>(
            $"SELECT TOP 1 CorrelationId FROM ClaimAuditLogs WHERE ClaimId = '{created.ClaimId}' AND EventType = '{AuditEventType.ClaimCreated}'"));
    }

    [Fact]
    public async Task Requests_without_a_token_are_rejected()
    {
        using var anonymous = Factory.CreateClient();

        var response = await anonymous.GetAsync("/api/claims");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Claims_of_another_organisation_are_not_found()
    {
        var created = await CreateClaimAsync();
        var other = await Factory.ClientForAsync(ApiFactory.OtherOrganisationUser);

        var response = await other.GetAsync($"/api/claims/{created.ClaimId}");

        await ProblemAsync(response, HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Claims_list_filters_searches_and_pages()
    {
        var target = await CreateClaimAsync(NewClaim(Policies.Coastal, causeOfLossCode: "COL-THEFT"));
        await CreateClaimAsync();

        var byCause = await GetAsync<PagedResult<ClaimSummaryDto>>("/api/claims?causeOfLossCode=COL-THEFT&pageSize=100");
        var bySearch = await GetAsync<PagedResult<ClaimSummaryDto>>($"/api/claims?search={target.ClaimNumber}");
        var byPolicy = await GetAsync<PagedResult<ClaimSummaryDto>>($"/api/claims?policyId={Policies.Coastal}&status=Draft&pageSize=100");
        var paged = await GetAsync<PagedResult<ClaimSummaryDto>>("/api/claims?page=1&pageSize=1");

        Assert.Contains(byCause.Items, c => c.ClaimId == target.ClaimId && c.CauseOfLossName == "Theft");
        Assert.All(byCause.Items, c => Assert.Equal("COL-THEFT", c.CauseOfLossCode));
        Assert.Equal(target.ClaimId, Assert.Single(bySearch.Items).ClaimId);
        Assert.All(byPolicy.Items, c => Assert.Equal("Coastal Builders Group", c.ClientName));
        Assert.Single(paged.Items);
        Assert.True(paged.TotalCount >= 2);
    }

    [Fact]
    public async Task Reference_data_and_policy_search_are_served()
    {
        var codes = await GetAsync<List<ClaimsModule.Application.ReferenceData.Dtos.CauseOfLossCodeDto>>("/api/reference/cause-of-loss-codes?perilCategory=Auto");
        var statuses = await GetAsync<List<ClaimsModule.Application.ReferenceData.Dtos.ClaimStatusDto>>("/api/reference/claim-statuses");
        var policies = await GetAsync<List<ClaimsModule.Application.ReferenceData.Dtos.PolicyDto>>("/api/policies/search?q=Meridian");
        var otherOrgPolicies = await GetAsync<List<ClaimsModule.Application.ReferenceData.Dtos.PolicyDto>>("/api/policies/search?q=Meridian", ApiFactory.OtherOrganisationUser);

        Assert.Equal(["COL-VEH-COL", "COL-VEH-COMP"], codes.Select(c => c.Code));
        Assert.Equal([ClaimStatus.Open], statuses.Single(s => s.Status == ClaimStatus.Draft).ValidNextStatuses);
        Assert.Equal("POL-2024-001001", Assert.Single(policies).PolicyNumber);
        Assert.Empty(otherOrgPolicies);
    }

    private static int SequenceOf(string claimNumber) => int.Parse(claimNumber[^7..], System.Globalization.CultureInfo.InvariantCulture);

    [GeneratedRegex(@"^CLM-\d{4}-\d{7}$")]
    private static partial Regex ClaimNumberPattern();
}

using System.Net;
using System.Net.Http.Json;
using ClaimsModule.API.Controllers;
using ClaimsModule.Api.IntegrationTests.Infrastructure;
using ClaimsModule.Application.Claims;
using ClaimsModule.Application.Common;
using ClaimsModule.Application.ReferenceData;
using ClaimsModule.Domain.Auditing;
using ClaimsModule.Domain.Claims;

namespace ClaimsModule.Api.IntegrationTests;

// Parties (BR-P-01/02), handler assignment, policy linking (BR-C-06), notes, validate, override (BR-R-05).
public sealed class ClaimMaintenanceTests(ApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task Parties_can_be_added_and_removed_but_not_the_last_claimant()
    {
        var claim = await CreateClaimAsync();
        var detail = await GetAsync<ClaimDetailDto>($"/api/claims/{claim.ClaimId}");
        var claimant = detail.Parties.Single(p => p.Role == PartyRole.Claimant);
        var client = await Factory.ClientForAsync(Users.Handler);

        var last = await client.DeleteAsync($"/api/claims/{claim.ClaimId}/parties/{claimant.PartyId}");
        Assert.Contains("BR-P-01", (await ProblemAsync(last, HttpStatusCode.UnprocessableEntity)).GetProperty("ruleCodes").EnumerateArray().Select(c => c.GetString()));

        var added = await client.PostAsJsonAsync(
            $"/api/claims/{claim.ClaimId}/parties",
            new AddPartyRequest(PartyRole.Claimant, PartyType.Person, "John", "Roe", null, "john@example.com", null, null),
            ApiFactory.Json);
        await EnsureStatusAsync(added, HttpStatusCode.Created);
        await EnsureStatusAsync(await client.DeleteAsync($"/api/claims/{claim.ClaimId}/parties/{claimant.PartyId}"), HttpStatusCode.NoContent);

        var parties = (await GetAsync<ClaimDetailDto>($"/api/claims/{claim.ClaimId}")).Parties;
        Assert.False(parties.Single(p => p.PartyId == claimant.PartyId).IsActive);
        Assert.Equal(1, await AuditCountAsync(claim.ClaimId, AuditEventType.PartyAdded));
        Assert.Equal(1, await AuditCountAsync(claim.ClaimId, AuditEventType.PartyRemoved));
    }

    [Fact]
    public async Task Invalid_party_input_is_rejected()
    {
        var claim = await CreateClaimAsync();

        var response = await PostAsync(Users.Handler, $"/api/claims/{claim.ClaimId}/parties",
            new AddPartyRequest(PartyRole.Witness, PartyType.Person, null, "Roe", null, "not-an-email", null, null));

        await ProblemAsync(response, HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Only_supervisors_and_managers_assign_known_handlers()
    {
        var claim = await CreateClaimAsync();
        var handler = await Factory.ClientForAsync(Users.Handler);
        var supervisor = await Factory.ClientForAsync(Users.Supervisor);

        var forbidden = await handler.PutAsJsonAsync($"/api/claims/{claim.ClaimId}/handler", new AssignHandlerRequest(Users.OtherHandlerId), ApiFactory.Json);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        var unknown = await supervisor.PutAsJsonAsync($"/api/claims/{claim.ClaimId}/handler", new AssignHandlerRequest(Guid.NewGuid()), ApiFactory.Json);
        await ProblemAsync(unknown, HttpStatusCode.UnprocessableEntity);

        var assigned = await supervisor.PutAsJsonAsync($"/api/claims/{claim.ClaimId}/handler", new AssignHandlerRequest(Users.OtherHandlerId), ApiFactory.Json);
        await EnsureStatusAsync(assigned, HttpStatusCode.OK);

        var list = await GetAsync<PagedResult<ClaimSummaryDto>>($"/api/claims?assignedHandlerId={Users.OtherHandlerId}&pageSize=100");
        Assert.Contains(list.Items, c => c.ClaimId == claim.ClaimId && c.AssignedHandlerName == "Henry Handler");
        Assert.Equal(1, await AuditCountAsync(claim.ClaimId, AuditEventType.HandlerAssigned));

        var handlers = await GetAsync<List<HandlerDto>>("/api/users/handlers");
        Assert.Equal(4, handlers.Count);
    }

    [Fact]
    public async Task Policy_can_be_linked_after_intake_and_relinked_only_by_the_assigned_handler_or_a_supervisor_before_reserves_exist()
    {
        var claim = await CreateClaimAsync(NewClaim(policyId: null));
        var handler = await Factory.ClientForAsync(Users.Handler);
        var other = await Factory.ClientForAsync(Users.OtherHandler);

        var linked = await handler.PutAsJsonAsync($"/api/claims/{claim.ClaimId}/policy", new LinkPolicyRequest(Policies.Active), ApiFactory.Json);
        await EnsureStatusAsync(linked, HttpStatusCode.OK);
        var issues = (await linked.Content.ReadFromJsonAsync<List<ValidationIssueDto>>(ApiFactory.Json))!;
        Assert.DoesNotContain(issues, i => i.RuleCode == "BR-C-06");

        var relinkByOther = await other.PutAsJsonAsync($"/api/claims/{claim.ClaimId}/policy", new LinkPolicyRequest(Policies.Expired), ApiFactory.Json);
        Assert.Equal(HttpStatusCode.Forbidden, relinkByOther.StatusCode);

        var relinked = await Factory.ClientForAsync(Users.Supervisor);
        var expired = await relinked.PutAsJsonAsync($"/api/claims/{claim.ClaimId}/policy", new LinkPolicyRequest(Policies.Expired), ApiFactory.Json);
        await EnsureStatusAsync(expired, HttpStatusCode.OK);
        Assert.Contains((await expired.Content.ReadFromJsonAsync<List<ValidationIssueDto>>(ApiFactory.Json))!, i => i.RuleCode == "BR-C-02" && !i.IsAcknowledged);

        await SubmitReserveOkAsync(claim.ClaimId, 1_000m);
        var withReserves = await relinked.PutAsJsonAsync($"/api/claims/{claim.ClaimId}/policy", new LinkPolicyRequest(Policies.Active), ApiFactory.Json);
        await ProblemAsync(withReserves, HttpStatusCode.UnprocessableEntity);
        Assert.Equal(2, await AuditCountAsync(claim.ClaimId, AuditEventType.PolicyLinked));
    }

    [Fact]
    public async Task Notes_validate_and_override_are_audited_and_gated()
    {
        var claim = await CreateClaimAsync();
        var handler = await Factory.ClientForAsync(Users.Handler);

        await EnsureStatusAsync(await handler.PutAsJsonAsync($"/api/claims/{claim.ClaimId}/notes", new UpdateNotesRequest("Called the claimant"), ApiFactory.Json), HttpStatusCode.NoContent);
        await EnsureStatusAsync(await PostAsync(Users.Handler, $"/api/claims/{claim.ClaimId}/validate"), HttpStatusCode.OK);

        Assert.Equal(HttpStatusCode.Forbidden, (await (await Factory.ClientForAsync(Users.Supervisor)).PutAsync($"/api/claims/{claim.ClaimId}/reserve-limit-override", null)).StatusCode);
        await EnsureStatusAsync(await (await Factory.ClientForAsync(Users.Manager)).PutAsync($"/api/claims/{claim.ClaimId}/reserve-limit-override", null), HttpStatusCode.NoContent);

        var detail = await GetAsync<ClaimDetailDto>($"/api/claims/{claim.ClaimId}");
        Assert.Equal(("Called the claimant", true), (detail.Notes, detail.ReserveLimitOverride));
        Assert.Equal(1, await AuditCountAsync(claim.ClaimId, AuditEventType.NotesUpdated));
        Assert.Equal(1, await AuditCountAsync(claim.ClaimId, AuditEventType.ReserveLimitOverrideGranted));

        var audit = await GetAsync<PagedResult<AuditEntryDto>>($"/api/claims/{claim.ClaimId}/audit?pageSize=2");
        Assert.Equal(AuditEventType.ReserveLimitOverrideGranted, audit.Items[0].EventType);
        Assert.Equal(2, audit.Items.Count);
    }
}

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ClaimsModule.API.Contracts.Claims;
using ClaimsModule.API.Contracts.Reserves;
using ClaimsModule.Application.Claims.Commands.CreateClaim;
using ClaimsModule.Application.Claims.Dtos;
using ClaimsModule.Application.Reserves.Commands.SubmitReserveTransaction;
using ClaimsModule.Application.Reserves.Dtos;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Reserves;

namespace ClaimsModule.Api.IntegrationTests.Infrastructure;

public static class Users
{
    public const string Handler = "hannah.handler";
    public const string OtherHandler = "henry.handler";
    public const string Supervisor = "sam.supervisor";
    public const string Manager = "mia.manager";

    public static readonly Guid HandlerId = Guid.Parse("a1f5c1d2-0000-4000-8000-000000000001");
    public static readonly Guid OtherHandlerId = Guid.Parse("a1f5c1d2-0000-4000-8000-000000000002");
    public static readonly Guid SupervisorId = Guid.Parse("a1f5c1d2-0000-4000-8000-000000000003");
}

public static class Policies
{
    public static readonly Guid Active = Guid.Parse("8d2f6b1a-0c4e-4f3a-9b1d-000000001001");
    public static readonly Guid Expired = Guid.Parse("8d2f6b1a-0c4e-4f3a-9b1d-000000000099");
    public static readonly Guid Coastal = Guid.Parse("8d2f6b1a-0c4e-4f3a-9b1d-000000002001");
}

[Collection(ApiCollection.Name)]
public abstract class ApiTestBase(ApiFactory factory)
{
    protected ApiFactory Factory { get; } = factory;

    protected static CreateClaimRequest NewClaim(
        Guid? policyId = null,
        DateTimeOffset? lossDate = null,
        string description = "Fire in the warehouse destroyed stored goods.",
        bool withClaimant = true,
        InitialReserveDto? initialReserve = null,
        string causeOfLossCode = "COL-FIRE") =>
        new(
            policyId,
            lossDate ?? DateTimeOffset.UtcNow.AddDays(-2),
            description,
            "Main street 1",
            causeOfLossCode,
            25_000m,
            null,
            withClaimant
                ? [new CreateClaimPartyDto(PartyRole.Claimant, PartyType.Person, "Jane", "Doe", null, "jane@example.com", null, null)]
                : [new CreateClaimPartyDto(PartyRole.Witness, PartyType.Company, null, null, "Acme", null, null, null)],
            [new CreateClaimRiskObjectDto(AssetType.Vehicle, "Delivery truck", "Burnt cabin", "VIN1", true)],
            initialReserve,
            null);

    protected async Task<CreateClaimResult> CreateClaimAsync(CreateClaimRequest? request = null, string user = Users.Handler)
    {
        var client = await Factory.ClientForAsync(user);
        var response = await client.PostAsJsonAsync("/api/claims", request ?? NewClaim(Policies.Active), ApiFactory.Json);
        await EnsureStatusAsync(response, HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<CreateClaimResult>(ApiFactory.Json))!;
    }

    protected async Task<ClaimStatusResult> ChangeStatusAsync(Guid claimId, ClaimStatus target, string user = Users.Handler, string? reason = null, bool acknowledge = false)
    {
        var response = await SendStatusAsync(claimId, target, user, reason, acknowledge);
        await EnsureStatusAsync(response, HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<ClaimStatusResult>(ApiFactory.Json))!;
    }

    protected async Task<HttpResponseMessage> SendStatusAsync(Guid claimId, ClaimStatus target, string user = Users.Handler, string? reason = null, bool acknowledge = false)
    {
        var client = await Factory.ClientForAsync(user);
        return await client.PutAsJsonAsync($"/api/claims/{claimId}/status", new ChangeClaimStatusRequest(target, reason, acknowledge), ApiFactory.Json);
    }

    protected async Task<HttpResponseMessage> SubmitReserveAsync(Guid claimId, decimal? amount, string user = Users.Handler, ReserveComponentType component = ReserveComponentType.Indemnity, ReserveTransactionType type = ReserveTransactionType.Add)
    {
        var client = await Factory.ClientForAsync(user);
        return await client.PostAsJsonAsync($"/api/claims/{claimId}/reserves", new SubmitReserveRequest(component, type, amount, "Reserve change"), ApiFactory.Json);
    }

    protected async Task<ReserveTransactionDto> SubmitReserveOkAsync(Guid claimId, decimal amount, string user = Users.Handler, ReserveComponentType component = ReserveComponentType.Indemnity)
    {
        var response = await SubmitReserveAsync(claimId, amount, user, component);
        await EnsureStatusAsync(response, HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<ReserveTransactionResult>(ApiFactory.Json))!.Transaction;
    }

    protected async Task<HttpResponseMessage> PostAsync(string user, string url, object? body = null)
    {
        var client = await Factory.ClientForAsync(user);
        return await client.PostAsJsonAsync(url, body ?? new { }, ApiFactory.Json);
    }

    protected async Task<T> GetAsync<T>(string url, string user = Users.Handler)
    {
        var client = await Factory.ClientForAsync(user);
        var response = await client.GetAsync(url);
        await EnsureStatusAsync(response, HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<T>(ApiFactory.Json))!;
    }

    protected async Task<ReserveTransactionDto> TransactionAsync(Guid claimId, Guid transactionId) =>
        (await GetAsync<ClaimReservesDto>($"/api/claims/{claimId}/reserves")).Transactions.Single(t => t.ReserveTransactionId == transactionId);

    protected Task<int> AuditCountAsync(Guid claimId, string eventType) =>
        Factory.ScalarAsync<int>($"SELECT COUNT(*) FROM ClaimAuditLogs WHERE ClaimId = '{claimId}' AND EventType = '{eventType}'");

    protected static async Task EnsureStatusAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        if (response.StatusCode != expected)
        {
            Assert.Fail($"Expected {(int)expected} but got {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        }
    }

    protected static async Task<JsonElement> ProblemAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        await EnsureStatusAsync(response, expected);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
    }

    protected static string[] ErrorKeys(JsonElement problem) =>
        problem.GetProperty("errors").EnumerateObject().Select(p => p.Name).ToArray();
}

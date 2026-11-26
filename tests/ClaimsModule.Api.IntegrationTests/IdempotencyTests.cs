using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using ClaimsModule.API.Idempotency;
using ClaimsModule.Api.IntegrationTests.Infrastructure;
using ClaimsModule.Application.Claims;
using ClaimsModule.Domain.Auditing;
using ClaimsModule.Infrastructure.BackgroundJobs;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;

namespace ClaimsModule.Api.IntegrationTests;

// [S] §10 "write operations are idempotent where an Idempotency-Key header is provided" (decision P3-3).
public sealed class IdempotencyTests(ApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task Same_key_and_body_replays_the_first_response_without_a_second_claim()
    {
        var key = NewKey();
        var description = $"Idempotent FNOL {key}";

        var request = NewClaim(Policies.Active, description: description);

        var first = await SendAsync(HttpMethod.Post, "/api/claims", Json(request), key);
        var second = await SendAsync(HttpMethod.Post, "/api/claims", Json(request), key);

        await EnsureStatusAsync(first, HttpStatusCode.Created);
        await EnsureStatusAsync(second, HttpStatusCode.Created);
        var firstClaim = (await first.Content.ReadFromJsonAsync<CreateClaimResult>(ApiFactory.Json))!;
        Assert.Equal(firstClaim.ClaimId, (await second.Content.ReadFromJsonAsync<CreateClaimResult>(ApiFactory.Json))!.ClaimId);
        Assert.False(first.Headers.Contains(IdempotencyHeaders.Replayed));
        Assert.Equal("true", second.Headers.GetValues(IdempotencyHeaders.Replayed).Single());
        Assert.Equal(1, await Factory.ScalarAsync<int>($"SELECT COUNT(*) FROM LossEvents WHERE LossDescription = N'{description}'"));
        Assert.Equal(1, await AuditCountAsync(firstClaim.ClaimId, AuditEventType.ClaimCreated));
    }

    [Fact]
    public async Task Reusing_a_key_with_a_different_request_is_rejected()
    {
        var key = NewKey();
        var original = NewClaim(Policies.Active);
        await EnsureStatusAsync(await SendAsync(HttpMethod.Post, "/api/claims", Json(original), key), HttpStatusCode.Created);

        var reused = await SendAsync(HttpMethod.Post, "/api/claims", Json(original with { PolicyId = Policies.Coastal }), key);

        Assert.Contains(IdempotencyHeaders.Key, ErrorKeys(await ProblemAsync(reused, HttpStatusCode.UnprocessableEntity)));
    }

    [Fact]
    public async Task Client_errors_are_stored_and_replayed()
    {
        var key = NewKey();
        var invalid = NewClaim(Policies.Active, description: "short");

        var first = await ProblemAsync(await SendAsync(HttpMethod.Post, "/api/claims", Json(invalid), key), HttpStatusCode.UnprocessableEntity);
        var replay = await SendAsync(HttpMethod.Post, "/api/claims", Json(invalid), key);

        var second = await ProblemAsync(replay, HttpStatusCode.UnprocessableEntity);
        Assert.Equal("true", replay.Headers.GetValues(IdempotencyHeaders.Replayed).Single());
        Assert.Equal(ErrorKeys(first), ErrorKeys(second));
        Assert.Equal(1, await RecordCountAsync(key));
    }

    [Fact]
    public async Task Server_errors_are_not_stored_so_the_client_can_retry_with_the_same_key()
    {
        var claim = await CreateClaimAsync();
        var key = NewKey();
        var url = $"/api/claims/{claim.ClaimId}/documents";
        byte[] pdf = [37, 80, 68, 70];
        Factory.Services.GetRequiredService<FlakyStorage>().FailNextUpload();

        var failed = await SendAsync(HttpMethod.Post, url, DocumentTests.Upload(pdf, boundary: "fixed-boundary"), key);
        Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
        Assert.Equal(0, await RecordCountAsync(key));

        await EnsureStatusAsync(await SendAsync(HttpMethod.Post, url, DocumentTests.Upload(pdf, boundary: "fixed-boundary"), key), HttpStatusCode.Created);
        var replay = await SendAsync(HttpMethod.Post, url, DocumentTests.Upload(pdf, boundary: "fixed-boundary"), key);

        await EnsureStatusAsync(replay, HttpStatusCode.Created);
        Assert.Equal("true", replay.Headers.GetValues(IdempotencyHeaders.Replayed).Single());
        Assert.Single(await GetAsync<List<DocumentDto>>(url));
    }

    [Fact]
    public async Task A_request_whose_key_is_still_in_flight_gets_409()
    {
        var key = NewKey();
        var request = NewClaim(Policies.Active);
        var resource = string.Create(CultureInfo.InvariantCulture, $"idempotency:{ApiFactory.DefaultOrganisationId:N}:{key}");

        await using (var connection = new SqlConnection(Factory.ConnectionString))
        {
            await connection.OpenAsync();
            await using var inFlight = (SqlTransaction)await connection.BeginTransactionAsync();
            await using (var command = new SqlCommand("EXEC sp_getapplock @Resource = @resource, @LockMode = 'Exclusive', @LockOwner = 'Transaction'", connection, inFlight))
            {
                command.Parameters.AddWithValue("@resource", resource);
                await command.ExecuteNonQueryAsync();
            }

            var concurrent = await SendAsync(HttpMethod.Post, "/api/claims", Json(request), key);
            Assert.Equal("IdempotencyConflict", (await ProblemAsync(concurrent, HttpStatusCode.Conflict)).GetProperty("type").GetString());
            await inFlight.RollbackAsync();
        }

        await EnsureStatusAsync(await SendAsync(HttpMethod.Post, "/api/claims", Json(request), key), HttpStatusCode.Created);
    }

    [Fact]
    public async Task Purge_job_removes_records_older_than_the_retention_period()
    {
        var key = NewKey();
        await EnsureStatusAsync(await SendAsync(HttpMethod.Post, "/api/claims", Json(NewClaim(Policies.Active)), key), HttpStatusCode.Created);

        try
        {
            Factory.Clock.Offset = TimeSpan.FromHours(23);
            await Factory.RunJobAsync<IdempotencyPurgeJob>(j => j.ExecuteAsync(ApiFactory.DefaultOrganisationId, Guid.NewGuid(), CancellationToken.None));
            Assert.Equal(1, await RecordCountAsync(key));

            Factory.Clock.Offset = TimeSpan.FromHours(25);
            await Factory.RunJobAsync<IdempotencyPurgeJob>(j => j.ExecuteAsync(ApiFactory.DefaultOrganisationId, Guid.NewGuid(), CancellationToken.None));
            Assert.Equal(0, await RecordCountAsync(key));
        }
        finally
        {
            Factory.Clock.Offset = TimeSpan.Zero;
        }
    }

    private static string NewKey() => Guid.NewGuid().ToString("N");

    private static JsonContent Json<T>(T body) => JsonContent.Create(body, options: ApiFactory.Json);

    private Task<int> RecordCountAsync(string key) => Factory.ScalarAsync<int>($"SELECT COUNT(*) FROM IdempotencyRecords WHERE [Key] = '{key}'");

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, HttpContent content, string key)
    {
        var client = await Factory.ClientForAsync(Users.Handler);
        using var request = new HttpRequestMessage(method, url) { Content = content };
        request.Headers.Add(IdempotencyHeaders.Key, key);
        return await client.SendAsync(request);
    }
}

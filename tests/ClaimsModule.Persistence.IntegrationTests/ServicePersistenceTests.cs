using ClaimsModule.Application.Abstractions;
using ClaimsModule.Domain.Auditing;
using ClaimsModule.Infrastructure.BackgroundJobs;
using ClaimsModule.Persistence.IntegrationTests.Infrastructure;
using ClaimsModule.Persistence.Repositories;
using ClaimsModule.Persistence.Services;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Persistence.IntegrationTests;

[Collection(DatabaseCollection.Name)]
public class ServicePersistenceTests(DatabaseFixture db)
{
    private static readonly Guid Organisation = DatabaseFixture.SeededOrganisationId;

    [Fact]
    public async Task Claim_numbers_are_sequential_per_organisation_and_year()
    {
        var organisation = Guid.NewGuid();

        var first = await NextNumberAsync(organisation, 2026);
        var second = await NextNumberAsync(organisation, 2026);
        var nextYear = await NextNumberAsync(organisation, 2027);

        Assert.Equal(["CLM-2026-0000001", "CLM-2026-0000002", "CLM-2027-0000001"], [first, second, nextYear]);
    }

    [Fact]
    public async Task Rolled_back_claim_numbers_leave_no_gap()
    {
        var organisation = Guid.NewGuid();
        await NextNumberAsync(organisation, 2026);

        await using (var context = db.CreateContext(TestUser.For(organisation)))
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => context.ExecuteInTransactionAsync<bool>(async ct =>
            {
                await new SqlClaimNumberGenerator(context).NextAsync(organisation, 2026, ct);
                throw new InvalidOperationException("FNOL failed after the number was drawn.");
            }));
        }

        Assert.Equal("CLM-2026-0000002", await NextNumberAsync(organisation, 2026));
    }

    [Fact]
    public async Task Concurrent_claim_numbers_are_distinct_and_gap_free()
    {
        var organisation = Guid.NewGuid();

        var numbers = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => NextNumberAsync(organisation, 2026)));

        Assert.Equal(
            Enumerable.Range(1, 10).Select(i => $"CLM-2026-{i:D7}"),
            numbers.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Claim_numbers_require_a_transaction()
    {
        await using var context = db.CreateContext(TestUser.For(Organisation));

        await Assert.ThrowsAsync<InvalidOperationException>(() => new SqlClaimNumberGenerator(context).NextAsync(Organisation, 2026));
    }

    [Fact]
    public async Task Audit_entries_carry_correlation_id_and_acting_user()
    {
        var user = TestUser.For(Organisation);
        var claimId = await SavedClaimIdAsync(user);
        var correlationId = Guid.NewGuid();

        await using (var context = db.CreateContext(user))
        {
            Append(context, new FixedCorrelation(correlationId), user, claimId, new { Status = "Draft" });
            await context.SaveChangesAsync();
        }

        await using var read = db.CreateContext(user);
        var entry = await read.AuditLogEntries.SingleAsync(a => a.ClaimId == claimId);
        Assert.Equal(correlationId, entry.CorrelationId);
        Assert.Equal(user.UserId, entry.CreatedByUserId);
        Assert.Equal("""{"status":"Draft"}""", entry.NewValue);
    }

    [Fact]
    public async Task Background_job_context_stamps_system_actor_and_job_correlation()
    {
        var claimId = await SavedClaimIdAsync(TestUser.For(Organisation));
        var job = new JobExecutionContext();
        var correlationId = Guid.NewGuid();
        job.Begin(Organisation, correlationId);
        var jobUser = new JobCurrentUser(job);

        await using (var context = db.CreateContext(jobUser))
        {
            Append(context, new JobCorrelationContext(job), jobUser, claimId);
            await context.SaveChangesAsync();
        }

        Assert.Equal(correlationId, await db.ScalarAsync<Guid>($"SELECT CorrelationId FROM ClaimAuditLogs WHERE ClaimId = '{claimId}'"));
        Assert.Equal(1, await db.ScalarAsync<int>($"SELECT COUNT(*) FROM ClaimAuditLogs WHERE ClaimId = '{claimId}' AND UserCreated IS NULL"));
    }

    [Fact]
    public async Task Audit_log_is_append_only_in_ef_and_in_the_database()
    {
        var user = TestUser.For(Organisation);
        var claimId = await SavedClaimIdAsync(user);
        await using (var context = db.CreateContext(user))
        {
            Append(context, new FixedCorrelation(Guid.NewGuid()), user, claimId);
            await context.SaveChangesAsync();
        }

        await using (var context = db.CreateContext(user))
        {
            var entry = await context.AuditLogEntries.SingleAsync(a => a.ClaimId == claimId);
            context.AuditLogEntries.Remove(entry);
            await Assert.ThrowsAsync<InvalidOperationException>(() => context.SaveChangesAsync());
        }

        var update = await Assert.ThrowsAsync<SqlException>(() => db.ExecuteAsync($"UPDATE ClaimAuditLogs SET Description = 'x' WHERE ClaimId = '{claimId}'"));
        var delete = await Assert.ThrowsAsync<SqlException>(() => db.ExecuteAsync($"DELETE FROM ClaimAuditLogs WHERE ClaimId = '{claimId}'"));
        Assert.Equal(51000, update.Number);
        Assert.Equal(51000, delete.Number);
    }

    private static void Append(ClaimsDbContext context, ICorrelationContext correlation, ICurrentUser user, Guid claimId, object? newValue = null) =>
        new AuditLogService(context, correlation, user, TimeProvider.System).Append(
            new AuditRecord(Organisation, claimId, AuditEventType.ClaimCreated, "Claim created.", NewValue: newValue));

    private async Task<string> NextNumberAsync(Guid organisation, int year)
    {
        await using var context = db.CreateContext(TestUser.For(organisation));
        var number = await context.ExecuteInTransactionAsync(ct => new SqlClaimNumberGenerator(context).NextAsync(organisation, year, ct));
        return number.Value;
    }

    private async Task<Guid> SavedClaimIdAsync(TestUser user)
    {
        var claim = TestData.Claim(Organisation);
        await using var context = db.CreateContext(user);
        new ClaimRepository(context).Add(claim);
        await context.SaveChangesAsync();
        return claim.Id;
    }
}

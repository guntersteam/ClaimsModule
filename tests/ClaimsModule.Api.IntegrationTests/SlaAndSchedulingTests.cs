using ClaimsModule.Api.IntegrationTests.Infrastructure;
using ClaimsModule.Domain.Auditing;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Infrastructure.BackgroundJobs;
using Hangfire;
using Hangfire.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace ClaimsModule.Api.IntegrationTests;

// [S] §12.2 SLA monitoring (decision: audit-only, at most once per claim per 24 h), decision P3-1 (per-organisation
// fan-out), P3-6 (Hangfire registration).
public sealed class SlaAndSchedulingTests(ApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task Sla_breach_is_logged_once_per_24_hours_without_touching_the_claim()
    {
        var claim = await CreateClaimAsync();
        await ChangeStatusAsync(claim.ClaimId, ClaimStatus.Open);
        var rowVersion = await RowVersionAsync(claim.ClaimId);

        await RunSlaAsync(TimeSpan.FromHours(47));
        Assert.Equal(0, await AuditCountAsync(claim.ClaimId, AuditEventType.SlaBreachDetected));

        await RunSlaAsync(TimeSpan.FromHours(49));
        await RunSlaAsync(TimeSpan.FromHours(49));
        await RunSlaAsync(TimeSpan.FromHours(72));
        Assert.Equal(1, await AuditCountAsync(claim.ClaimId, AuditEventType.SlaBreachDetected));

        await RunSlaAsync(TimeSpan.FromHours(74));
        Assert.Equal(2, await AuditCountAsync(claim.ClaimId, AuditEventType.SlaBreachDetected));
        Assert.Equal(rowVersion, await RowVersionAsync(claim.ClaimId));
    }

    [Fact]
    public async Task Parallel_sla_runs_for_one_organisation_log_each_breach_once()
    {
        var claim = await CreateClaimAsync();

        await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => RunSlaAsync(TimeSpan.FromHours(200), resetClock: false)));
        Factory.Clock.Offset = TimeSpan.Zero;

        Assert.Equal(1, await AuditCountAsync(claim.ClaimId, AuditEventType.SlaBreachDetected));
    }

    [Fact]
    public async Task Sla_monitoring_of_one_organisation_ignores_other_organisations()
    {
        var other = await CreateClaimAsync(NewClaim(policyId: null), ApiFactory.OtherOrganisationUser);

        await RunSlaAsync(TimeSpan.FromHours(300));

        Assert.Equal(0, await AuditCountAsync(other.ClaimId, AuditEventType.SlaBreachDetected));
    }

    [Fact]
    public async Task Recurring_dispatch_fans_out_one_job_per_organisation_with_fresh_correlation_ids()
    {
        await CreateClaimAsync();
        await CreateClaimAsync(NewClaim(policyId: null), ApiFactory.OtherOrganisationUser);
        var before = Factory.Jobs.Of<SlaMonitoringJob>().Count;

        await Factory.RunJobAsync<TenantFanOutJob>(j => j.DispatchSlaMonitoringAsync(CancellationToken.None));

        var dispatched = Factory.Jobs.Of<SlaMonitoringJob>().Skip(before).ToList();
        Assert.Equal(new[] { ApiFactory.DefaultOrganisationId, ApiFactory.OtherOrganisationId }.Order(), dispatched.Select(j => (Guid)j.Args[0]).Order());
        Assert.Equal(2, dispatched.Select(j => (Guid)j.Args[1]).Distinct().Count());
    }

    [Fact]
    public void Recurring_jobs_are_registered_in_real_hangfire_storage()
    {
        var storage = Factory.Services.GetRequiredService<JobStorage>();

        RecurringJobRegistration.Register(new RecurringJobManager(storage), new BackgroundJobOptions());

        using var connection = storage.GetConnection();
        var recurring = connection.GetRecurringJobs().ToDictionary(j => j.Id);
        Assert.Equal("*/15 * * * *", recurring[RecurringJobIds.SlaMonitoring].Cron);
        Assert.Equal("*/15 * * * *", recurring[RecurringJobIds.GlPostingRecovery].Cron);
        Assert.Equal("0 * * * *", recurring[RecurringJobIds.IdempotencyPurge].Cron);
        Assert.All(recurring.Values, j => Assert.Equal(typeof(TenantFanOutJob), j.Job.Type));
    }

    [Fact]
    public void Per_organisation_jobs_do_not_run_concurrently()
    {
        foreach (var type in new[] { typeof(SlaMonitoringJob), typeof(GlPostingRecoveryJob) })
        {
            Assert.NotNull(type.GetMethod("ExecuteAsync")!.Attribute<DisableConcurrentExecutionAttribute>());
        }
    }

    private Task<byte[]> RowVersionAsync(Guid claimId) => Factory.ScalarAsync<byte[]>($"SELECT RowVer FROM Claims WHERE ClaimId = '{claimId}'");

    private async Task RunSlaAsync(TimeSpan clockOffset, bool resetClock = true)
    {
        try
        {
            Factory.Clock.Offset = clockOffset;
            await Factory.RunJobAsync<SlaMonitoringJob>(j => j.ExecuteAsync(ApiFactory.DefaultOrganisationId, Guid.NewGuid(), CancellationToken.None));
        }
        finally
        {
            if (resetClock)
            {
                Factory.Clock.Offset = TimeSpan.Zero;
            }
        }
    }
}

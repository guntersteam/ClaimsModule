using Hangfire;

namespace ClaimsModule.Infrastructure.BackgroundJobs;

public static class RecurringJobRegistration
{
    public static void Register(IRecurringJobManager manager, BackgroundJobOptions options)
    {
        ArgumentNullException.ThrowIfNull(manager);
        ArgumentNullException.ThrowIfNull(options);

        manager.AddOrUpdate<TenantFanOutJob>(RecurringJobIds.SlaMonitoring, j => j.DispatchSlaMonitoringAsync(CancellationToken.None), options.SlaMonitoringCron);
        manager.AddOrUpdate<TenantFanOutJob>(RecurringJobIds.GlPostingRecovery, j => j.DispatchGlPostingRecoveryAsync(CancellationToken.None), options.GlPostingRecoveryCron);
        manager.AddOrUpdate<TenantFanOutJob>(RecurringJobIds.IdempotencyPurge, j => j.DispatchIdempotencyPurgeAsync(CancellationToken.None), options.IdempotencyPurgeCron);
    }
}

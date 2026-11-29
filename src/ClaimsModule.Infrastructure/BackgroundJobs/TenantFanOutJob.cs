using ClaimsModule.Application.Abstractions;
using Hangfire;
using Microsoft.Extensions.Logging;

namespace ClaimsModule.Infrastructure.BackgroundJobs;

public sealed class TenantFanOutJob(IOrganisationQueries organisations, IBackgroundJobClient jobs, ILogger<TenantFanOutJob> logger)
{
    [AutomaticRetry(Attempts = 3)]
    public Task DispatchSlaMonitoringAsync(CancellationToken cancellationToken) =>
        FanOutAsync(nameof(SlaMonitoringJob), org => jobs.Enqueue<SlaMonitoringJob>(j => j.ExecuteAsync(org, Guid.NewGuid(), CancellationToken.None)), cancellationToken);

    [AutomaticRetry(Attempts = 3)]
    public Task DispatchGlPostingRecoveryAsync(CancellationToken cancellationToken) =>
        FanOutAsync(nameof(GlPostingRecoveryJob), org => jobs.Enqueue<GlPostingRecoveryJob>(j => j.ExecuteAsync(org, Guid.NewGuid(), CancellationToken.None)), cancellationToken);

    [AutomaticRetry(Attempts = 3)]
    public Task DispatchIdempotencyPurgeAsync(CancellationToken cancellationToken) =>
        FanOutAsync(nameof(IdempotencyPurgeJob), org => jobs.Enqueue<IdempotencyPurgeJob>(j => j.ExecuteAsync(org, Guid.NewGuid(), CancellationToken.None)), cancellationToken);

    private async Task FanOutAsync(string jobName, Func<Guid, string> enqueue, CancellationToken cancellationToken)
    {
        var organisationIds = await organisations.ListOrganisationIdsAsync(cancellationToken);
        foreach (var organisationId in organisationIds)
        {
            enqueue(organisationId);
        }

        logger.LogInformation("Enqueued {JobName} for {Count} organisations.", jobName, organisationIds.Count);
    }
}

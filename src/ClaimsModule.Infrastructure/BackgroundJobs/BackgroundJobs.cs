using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.BackgroundProcessing;
using ClaimsModule.Application.Claims;
using Hangfire;
using Hangfire.Server;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ClaimsModule.Infrastructure.BackgroundJobs;

public sealed class BackgroundJobOptions
{
    public const string SectionName = "BackgroundJobs";

    public bool ServerEnabled { get; init; } = true;

    public int? WorkerCount { get; init; }

    public string SlaMonitoringCron { get; init; } = "*/15 * * * *";

    public string GlPostingRecoveryCron { get; init; } = "*/15 * * * *";

    public TimeSpan GlPostingRecoveryThreshold { get; init; } = TimeSpan.FromMinutes(5);

    public string IdempotencyPurgeCron { get; init; } = "0 * * * *";

    public TimeSpan IdempotencyRetention { get; init; } = TimeSpan.FromHours(24);
}

public static class RecurringJobIds
{
    public const string SlaMonitoring = "sla-monitoring";
    public const string GlPostingRecovery = "gl-posting-recovery";
    public const string IdempotencyPurge = "idempotency-purge";
}

// [S] §6.5 / §12.1 PostGLReserveChangeJob. All business work happens in the idempotent command; the job only sets up
// the tenant/correlation context and turns "retries exhausted" into PostingStatus = Failed.
public sealed class PostGlReserveChangeJob(
    JobExecutionContext jobContext,
    ISender sender,
    IServiceScopeFactory scopeFactory,
    ILogger<PostGlReserveChangeJob> logger)
{
    public const int MaxRetryAttempts = 10;

    [AutomaticRetry(Attempts = MaxRetryAttempts, OnAttemptsExceeded = AttemptsExceededAction.Fail)]
    [JobDisplayName("GL posting {4}")]
    public async Task ExecuteAsync(
        Guid organisationId,
        Guid correlationId,
        Guid reserveTransactionId,
        Guid claimId,
        string idempotencyKey,
        PerformContext? performContext,
        CancellationToken cancellationToken)
    {
        jobContext.Begin(organisationId, correlationId);
        var jobId = performContext?.BackgroundJob.Id;
        using var scope = logger.BeginScope(new Dictionary<string, object?> { ["CorrelationId"] = correlationId, ["IdempotencyKey"] = idempotencyKey, ["JobId"] = jobId });

        try
        {
            var posted = await sender.Send(new PostReserveToGeneralLedgerCommand(reserveTransactionId, claimId, idempotencyKey, jobId), cancellationToken);
            logger.LogInformation("GL posting {IdempotencyKey} finished (newly posted: {Posted}).", idempotencyKey, posted);
        }
        catch (Exception ex) when (IsFinalAttempt(performContext))
        {
            logger.LogError(ex, "GL posting {IdempotencyKey} failed on the final attempt; marking it Failed.", idempotencyKey);
            await MarkFailedAsync(organisationId, correlationId, reserveTransactionId, claimId, idempotencyKey, jobId, ex.Message);
            throw;
        }
    }

    private static bool IsFinalAttempt(PerformContext? performContext) =>
        (performContext?.GetJobParameter<int>("RetryCount") ?? 0) >= MaxRetryAttempts;

    // A fresh scope: the failed attempt's DbContext may hold a broken unit of work.
    private async Task MarkFailedAsync(Guid organisationId, Guid correlationId, Guid transactionId, Guid claimId, string key, string? jobId, string reason)
    {
        await using var failureScope = scopeFactory.CreateAsyncScope();
        failureScope.ServiceProvider.GetRequiredService<JobExecutionContext>().Begin(organisationId, correlationId);
        await failureScope.ServiceProvider.GetRequiredService<ISender>()
            .Send(new MarkReservePostingFailedCommand(transactionId, claimId, key, jobId, reason), CancellationToken.None);
    }
}

// [S] §12.2 SLA monitoring for one organisation (decision P3-1).
public sealed class SlaMonitoringJob(JobExecutionContext jobContext, ISender sender, ILogger<SlaMonitoringJob> logger)
{
    [DisableConcurrentExecution(timeoutInSeconds: 300)]
    [AutomaticRetry(Attempts = 3)]
    [JobDisplayName("SLA monitoring {0}")]
    public async Task ExecuteAsync(Guid organisationId, Guid correlationId, CancellationToken cancellationToken)
    {
        jobContext.Begin(organisationId, correlationId);
        var flagged = await sender.Send(new DetectSlaBreachesCommand(), cancellationToken);
        logger.LogInformation("SLA monitoring for organisation {OrganisationId} flagged {Count} claims (correlation {CorrelationId}).", organisationId, flagged, correlationId);
    }
}

// Decision P3-2: re-enqueue effective postings that are still Pending after the threshold.
public sealed class GlPostingRecoveryJob(JobExecutionContext jobContext, ISender sender, IOptions<BackgroundJobOptions> options)
{
    [DisableConcurrentExecution(timeoutInSeconds: 300)]
    [AutomaticRetry(Attempts = 3)]
    [JobDisplayName("GL posting recovery {0}")]
    public async Task ExecuteAsync(Guid organisationId, Guid correlationId, CancellationToken cancellationToken)
    {
        jobContext.Begin(organisationId, correlationId);
        await sender.Send(new RecoverPendingGlPostingsCommand(options.Value.GlPostingRecoveryThreshold), cancellationToken);
    }
}

// Decision P3-3: purge Idempotency-Key records older than the retention period.
public sealed class IdempotencyPurgeJob(JobExecutionContext jobContext, ISender sender, IOptions<BackgroundJobOptions> options, ILogger<IdempotencyPurgeJob> logger)
{
    [AutomaticRetry(Attempts = 3)]
    [JobDisplayName("Idempotency purge {0}")]
    public async Task ExecuteAsync(Guid organisationId, Guid correlationId, CancellationToken cancellationToken)
    {
        jobContext.Begin(organisationId, correlationId);
        var purged = await sender.Send(new PurgeIdempotencyRecordsCommand(options.Value.IdempotencyRetention), cancellationToken);
        logger.LogInformation("Purged {Count} idempotency records for organisation {OrganisationId}.", purged, organisationId);
    }
}

// Recurring entry points: enqueue one tenant-scoped job per organisation (decision P3-1).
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

public sealed class HangfireGlPostingScheduler(IBackgroundJobClient jobs, ICorrelationContext correlation, ILogger<HangfireGlPostingScheduler> logger) : IGlPostingScheduler
{
    public void SchedulePosting(GlPostingRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var correlationId = correlation.CorrelationId;
        var jobId = jobs.Enqueue<PostGlReserveChangeJob>(j => j.ExecuteAsync(
            request.OrganisationId, correlationId, request.ReserveTransactionId, request.ClaimId, request.IdempotencyKey, null, CancellationToken.None));
        logger.LogInformation("Enqueued GL posting {IdempotencyKey} as job {JobId}.", request.IdempotencyKey, jobId);
    }
}

public sealed class SimulatedGeneralLedger(ILogger<SimulatedGeneralLedger> logger) : IGeneralLedger
{
    public Task PostAsync(GlJournalEntry entry, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        logger.LogInformation(
            "Simulated GL journal {IdempotencyKey}: DR {Debit} / CR {Credit}, amount {Amount}.",
            entry.IdempotencyKey,
            entry.DebitAccount,
            entry.CreditAccount,
            entry.Amount);
        return Task.CompletedTask;
    }
}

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

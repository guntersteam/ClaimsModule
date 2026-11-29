using ClaimsModule.Application.Abstractions;
using Hangfire;
using Microsoft.Extensions.Logging;

namespace ClaimsModule.Infrastructure.BackgroundJobs;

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

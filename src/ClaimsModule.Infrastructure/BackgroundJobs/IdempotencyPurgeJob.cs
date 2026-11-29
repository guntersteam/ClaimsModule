using ClaimsModule.Application.BackgroundProcessing.Commands.PurgeIdempotencyRecords;
using Hangfire;
using MediatR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ClaimsModule.Infrastructure.BackgroundJobs;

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

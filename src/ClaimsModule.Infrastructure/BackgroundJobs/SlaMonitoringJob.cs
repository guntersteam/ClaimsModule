using ClaimsModule.Application.BackgroundProcessing.Commands.DetectSlaBreaches;
using Hangfire;
using MediatR;
using Microsoft.Extensions.Logging;

namespace ClaimsModule.Infrastructure.BackgroundJobs;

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

using ClaimsModule.Application.BackgroundProcessing.Commands.RecoverPendingGlPostings;
using Hangfire;
using MediatR;
using Microsoft.Extensions.Options;

namespace ClaimsModule.Infrastructure.BackgroundJobs;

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

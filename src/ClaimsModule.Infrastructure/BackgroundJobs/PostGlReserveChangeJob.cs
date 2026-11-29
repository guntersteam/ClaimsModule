using ClaimsModule.Application.BackgroundProcessing.Commands.MarkReservePostingFailed;
using ClaimsModule.Application.BackgroundProcessing.Commands.PostReserveToGeneralLedger;
using Hangfire;
using Hangfire.Server;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace ClaimsModule.Infrastructure.BackgroundJobs;

// All business work happens in the idempotent command; the job only sets up the tenant/correlation context and
// turns "retries exhausted" into PostingStatus = Failed.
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

    private async Task MarkFailedAsync(Guid organisationId, Guid correlationId, Guid transactionId, Guid claimId, string key, string? jobId, string reason)
    {
        await using var failureScope = scopeFactory.CreateAsyncScope();
        failureScope.ServiceProvider.GetRequiredService<JobExecutionContext>().Begin(organisationId, correlationId);
        await failureScope.ServiceProvider.GetRequiredService<ISender>()
            .Send(new MarkReservePostingFailedCommand(transactionId, claimId, key, jobId, reason), CancellationToken.None);
    }
}

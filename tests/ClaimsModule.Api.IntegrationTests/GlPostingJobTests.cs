using System.Net;
using ClaimsModule.Api.IntegrationTests.Infrastructure;
using ClaimsModule.Application.Common;
using ClaimsModule.Domain.Auditing;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Infrastructure.BackgroundJobs;
using Hangfire;
using Hangfire.Common;
using Hangfire.Server;
using Hangfire.States;
using Microsoft.Extensions.DependencyInjection;

namespace ClaimsModule.Api.IntegrationTests;

// [S] §6.5 / §12.1 PostGLReserveChangeJob, BR-R-06 idempotent posting, decisions P3-2 (recovery) and P3-5 (manual retry).
// Jobs run in-process against the real database; the recorded Hangfire job (type, method, arguments) is executed as-is.
public sealed class GlPostingJobTests(ApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task Executing_the_same_job_twice_posts_once()
    {
        var (claimId, transactionId, job) = await AutoApprovedPostingAsync();

        await Factory.RunRecordedJobAsync(job);
        await Factory.RunRecordedJobAsync(job);

        Assert.Equal(PostingStatus.Posted, (await TransactionAsync(claimId, transactionId)).PostingStatus);
        Assert.Single(Factory.GeneralLedger.Received, k => k == KeyOf(job));
        Assert.Equal(1, await AuditCountAsync(claimId, AuditEventType.GlPostingSimulated));
    }

    [Fact]
    public async Task Retrying_after_a_simulated_gl_outage_posts_once()
    {
        var (claimId, transactionId, job) = await AutoApprovedPostingAsync();
        Factory.GeneralLedger.FailNext(1);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Factory.RunRecordedJobAsync(job));
        Assert.Equal(PostingStatus.Pending, (await TransactionAsync(claimId, transactionId)).PostingStatus);

        await Factory.RunRecordedJobAsync(job);
        Assert.Equal(PostingStatus.Posted, (await TransactionAsync(claimId, transactionId)).PostingStatus);
        Assert.Equal(1, await AuditCountAsync(claimId, AuditEventType.GlPostingSimulated));
        Assert.Equal(0, await AuditCountAsync(claimId, AuditEventType.GlPostingFailed));
    }

    [Fact]
    public async Task Failure_after_the_gl_accepted_the_entry_is_reconciled_by_the_idempotency_key()
    {
        var (claimId, transactionId, job) = await AutoApprovedPostingAsync();
        Factory.GeneralLedger.FailAfterAcceptingNext(1);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Factory.RunRecordedJobAsync(job));
        Assert.Equal(PostingStatus.Pending, (await TransactionAsync(claimId, transactionId)).PostingStatus);

        await Factory.RunRecordedJobAsync(job);

        // The GL saw the same idempotency key twice: de-duplication on the ledger side relies on that key (BR-R-06).
        Assert.Equal(2, Factory.GeneralLedger.Received.Count(k => k == KeyOf(job)));
        Assert.Equal(PostingStatus.Posted, (await TransactionAsync(claimId, transactionId)).PostingStatus);
        Assert.Equal(1, await AuditCountAsync(claimId, AuditEventType.GlPostingSimulated));
    }

    [Fact]
    public async Task Re_execution_after_a_worker_interruption_completes_the_posting()
    {
        var (claimId, transactionId, job) = await AutoApprovedPostingAsync();
        using var shutdown = new CancellationTokenSource();
        await shutdown.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Factory.RunJobAsync<PostGlReserveChangeJob>(j =>
            j.ExecuteAsync(OrgOf(job), Guid.NewGuid(), transactionId, claimId, KeyOf(job), null, shutdown.Token)));
        Assert.Equal(PostingStatus.Pending, (await TransactionAsync(claimId, transactionId)).PostingStatus);

        await Factory.RunRecordedJobAsync(job);
        Assert.Equal(PostingStatus.Posted, (await TransactionAsync(claimId, transactionId)).PostingStatus);
    }

    [Fact]
    public async Task Concurrent_executions_of_the_same_posting_commit_once()
    {
        var (claimId, transactionId, job) = await AutoApprovedPostingAsync();

        var failures = (await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => CaptureAsync(() => Factory.RunRecordedJobAsync(job))))).OfType<Exception>().ToList();
        Assert.All(failures, ex => Assert.IsType<ConcurrencyConflictException>(ex));

        // Hangfire retries the losers; the retry finds the transaction Posted and does nothing.
        await Factory.RunRecordedJobAsync(job);
        Assert.Equal(PostingStatus.Posted, (await TransactionAsync(claimId, transactionId)).PostingStatus);
        Assert.Equal(1, await AuditCountAsync(claimId, AuditEventType.GlPostingSimulated));
    }

    [Fact]
    public async Task Duplicate_enqueue_from_the_recovery_sweep_posts_once()
    {
        var (claimId, transactionId, job) = await AutoApprovedPostingAsync();
        var (_, failedId, _) = await FailedPostingAsync();
        var pendingApproval = await SubmitReserveOkAsync(claimId, 50_000m, component: ReserveComponentType.Expense);

        await RunRecoveryAsync(TimeSpan.Zero);
        Assert.Single(JobsFor(transactionId));

        await RunRecoveryAsync(TimeSpan.FromMinutes(6));
        Assert.Equal(2, JobsFor(transactionId).Count);
        Assert.Single(JobsFor(failedId));
        Assert.Empty(JobsFor(pendingApproval.ReserveTransactionId));

        foreach (var enqueued in JobsFor(transactionId))
        {
            await Factory.RunRecordedJobAsync(enqueued);
        }

        Assert.Equal(PostingStatus.Posted, (await TransactionAsync(claimId, transactionId)).PostingStatus);
        Assert.Equal(1, await AuditCountAsync(claimId, AuditEventType.GlPostingSimulated));
        Assert.Equal(job.Args[4], JobsFor(transactionId)[1].Args[4]);
    }

    [Fact]
    public async Task Final_attempt_marks_the_posting_failed_and_manual_retry_posts_it()
    {
        var (claimId, transactionId, _) = await FailedPostingAsync();
        Assert.Equal(PostingStatus.Failed, (await TransactionAsync(claimId, transactionId)).PostingStatus);
        Assert.Equal(1, await AuditCountAsync(claimId, AuditEventType.GlPostingFailed));

        var retried = await PostAsync(Users.OtherHandler, $"/api/claims/{claimId}/reserves/{transactionId}/retry-posting");
        await EnsureStatusAsync(retried, HttpStatusCode.Accepted);
        Assert.Equal(PostingStatus.Pending, (await TransactionAsync(claimId, transactionId)).PostingStatus);
        Assert.Equal(1, await AuditCountAsync(claimId, AuditEventType.GlPostingRetried));
        Assert.Equal(
            "Simulated GL outage.",
            await Factory.ScalarAsync<string>($"SELECT TOP 1 JSON_VALUE(OldValue, '$.previousFailureReason') FROM ClaimAuditLogs WHERE ClaimId = '{claimId}' AND EventType = '{AuditEventType.GlPostingRetried}'"));

        await Factory.RunRecordedJobAsync(JobsFor(transactionId)[^1]);
        Assert.Equal(PostingStatus.Posted, (await TransactionAsync(claimId, transactionId)).PostingStatus);

        await ProblemAsync(await PostAsync(Users.Handler, $"/api/claims/{claimId}/reserves/{transactionId}/retry-posting"), HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Double_clicked_retry_enqueues_one_job()
    {
        var (claimId, transactionId, _) = await FailedPostingAsync();
        var url = $"/api/claims/{claimId}/reserves/{transactionId}/retry-posting";

        var responses = await Task.WhenAll(PostAsync(Users.Handler, url), PostAsync(Users.Handler, url), PostAsync(Users.Supervisor, url));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Accepted);
        Assert.All(responses.Where(r => r.StatusCode != HttpStatusCode.Accepted), r => Assert.Contains(r.StatusCode, new[] { HttpStatusCode.Conflict, HttpStatusCode.UnprocessableEntity }));
        Assert.Equal(2, JobsFor(transactionId).Count);
        Assert.Equal(1, await AuditCountAsync(claimId, AuditEventType.GlPostingRetried));
    }

    [Fact]
    public void Posting_job_retries_ten_times_before_failing()
    {
        var method = typeof(PostGlReserveChangeJob).GetMethod(nameof(PostGlReserveChangeJob.ExecuteAsync))!;

        var retry = method.Attribute<AutomaticRetryAttribute>()!;

        Assert.Equal((10, AttemptsExceededAction.Fail), (retry.Attempts, retry.OnAttemptsExceeded));
    }

    private static string KeyOf(Job job) => (string)job.Args[4];

    private static Guid OrgOf(Job job) => (Guid)job.Args[0];

    private static async Task<Exception?> CaptureAsync(Func<Task> action)
    {
        try
        {
            await action();
            return null;
        }
        catch (Exception ex)
        {
            return ex;
        }
    }

    private List<Job> JobsFor(Guid transactionId) => Factory.Jobs.Of<PostGlReserveChangeJob>().Where(j => (Guid)j.Args[2] == transactionId).ToList();

    private async Task<(Guid ClaimId, Guid TransactionId, Job Job)> AutoApprovedPostingAsync()
    {
        var claim = await CreateClaimAsync();
        var transaction = await SubmitReserveOkAsync(claim.ClaimId, 2_500m);
        return (claim.ClaimId, transaction.ReserveTransactionId, Assert.Single(JobsFor(transaction.ReserveTransactionId)));
    }

    // Runs the recorded job as Hangfire's last attempt: a real job row in Hangfire storage with RetryCount = 10.
    private async Task<(Guid ClaimId, Guid TransactionId, Job Job)> FailedPostingAsync()
    {
        var (claimId, transactionId, job) = await AutoApprovedPostingAsync();
        var storage = Factory.Services.GetRequiredService<JobStorage>();
        var jobId = new BackgroundJobClient(storage).Create(job, new ScheduledState(TimeSpan.FromDays(1)));
        using var connection = storage.GetConnection();
        var performContext = new PerformContext(storage, connection, new BackgroundJob(jobId, job, DateTime.UtcNow), new JobCancellationToken(false));
        performContext.SetJobParameter("RetryCount", PostGlReserveChangeJob.MaxRetryAttempts);
        Factory.GeneralLedger.FailNext(1);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Factory.RunJobAsync<PostGlReserveChangeJob>(j =>
            j.ExecuteAsync(OrgOf(job), (Guid)job.Args[1], transactionId, claimId, KeyOf(job), performContext, CancellationToken.None)));
        return (claimId, transactionId, job);
    }

    private async Task RunRecoveryAsync(TimeSpan clockOffset)
    {
        try
        {
            Factory.Clock.Offset = clockOffset;
            await Factory.RunJobAsync<GlPostingRecoveryJob>(j => j.ExecuteAsync(ApiFactory.DefaultOrganisationId, Guid.NewGuid(), CancellationToken.None));
        }
        finally
        {
            Factory.Clock.Offset = TimeSpan.Zero;
        }
    }
}

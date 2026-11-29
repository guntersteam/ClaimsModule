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

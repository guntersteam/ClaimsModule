namespace ClaimsModule.Infrastructure.BackgroundJobs;

public static class RecurringJobIds
{
    public const string SlaMonitoring = "sla-monitoring";
    public const string GlPostingRecovery = "gl-posting-recovery";
    public const string IdempotencyPurge = "idempotency-purge";
}

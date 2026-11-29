using ClaimsModule.Application.Abstractions;

namespace ClaimsModule.Infrastructure.BackgroundJobs;

public sealed class JobCorrelationContext(JobExecutionContext context) : ICorrelationContext
{
    public Guid CorrelationId => context.IsActive
        ? context.CorrelationId
        : throw new InvalidOperationException("The job execution context has not been started.");
}

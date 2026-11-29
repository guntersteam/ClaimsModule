using ClaimsModule.Application.Abstractions;
using ClaimsModule.Infrastructure.BackgroundJobs;

namespace ClaimsModule.API.ExecutionContext;

internal sealed class ExecutionCorrelationContext(
    JobExecutionContext job,
    JobCorrelationContext jobCorrelation,
    HttpCorrelationContext httpCorrelation) : ICorrelationContext
{
    public Guid CorrelationId => job.IsActive ? jobCorrelation.CorrelationId : httpCorrelation.CorrelationId;
}

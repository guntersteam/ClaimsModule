using ClaimsModule.Application.Abstractions;
using ClaimsModule.Domain.Shared;

namespace ClaimsModule.Infrastructure.BackgroundJobs;

// Jobs have no HttpContext: a job receives the organisation and correlation id as arguments and calls Begin before
// doing any work (decision Q11).
public sealed class JobExecutionContext
{
    public bool IsActive { get; private set; }

    public Guid OrganisationId { get; private set; }

    public Guid CorrelationId { get; private set; }

    public void Begin(Guid organisationId, Guid correlationId)
    {
        if (IsActive)
        {
            throw new InvalidOperationException("The job execution context has already been started.");
        }

        if (organisationId == Guid.Empty)
        {
            throw new ArgumentException("A job must run for a specific organisation.", nameof(organisationId));
        }

        if (correlationId == Guid.Empty)
        {
            throw new ArgumentException("A job must carry a correlation id.", nameof(correlationId));
        }

        OrganisationId = organisationId;
        CorrelationId = correlationId;
        IsActive = true;
    }
}

// The system actor of a background job: no user, scoped to the organisation passed to the job.
public sealed class JobCurrentUser(JobExecutionContext context) : ICurrentUser
{
    public bool IsAuthenticated => false;

    public bool IsSystem => true;

    public Guid? UserId => null;

    public string? DisplayName => "system";

    public UserRole? Role => null;

    public Guid? OrganisationId => context.IsActive ? context.OrganisationId : null;
}

public sealed class JobCorrelationContext(JobExecutionContext context) : ICorrelationContext
{
    public Guid CorrelationId => context.IsActive
        ? context.CorrelationId
        : throw new InvalidOperationException("The job execution context has not been started.");
}

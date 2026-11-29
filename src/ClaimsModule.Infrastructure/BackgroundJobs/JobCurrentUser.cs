using ClaimsModule.Application.Abstractions;
using ClaimsModule.Domain.Shared;

namespace ClaimsModule.Infrastructure.BackgroundJobs;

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

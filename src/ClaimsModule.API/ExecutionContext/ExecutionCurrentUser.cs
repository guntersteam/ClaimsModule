using ClaimsModule.Application.Abstractions;
using ClaimsModule.Domain.Shared;
using ClaimsModule.Infrastructure.BackgroundJobs;

namespace ClaimsModule.API.ExecutionContext;

// Routes ICurrentUser / ICorrelationContext to the job context while a background job has started one, and to the
// HTTP request otherwise. The decision is made on every access, so it does not matter which service was created first.
internal sealed class ExecutionCurrentUser(JobExecutionContext job, JobCurrentUser jobUser, HttpCurrentUser httpUser) : ICurrentUser
{
    private ICurrentUser Current => job.IsActive ? jobUser : httpUser;

    public bool IsAuthenticated => Current.IsAuthenticated;

    public bool IsSystem => Current.IsSystem;

    public Guid? UserId => Current.UserId;

    public string? DisplayName => Current.DisplayName;

    public UserRole? Role => Current.Role;

    public Guid? OrganisationId => Current.OrganisationId;
}

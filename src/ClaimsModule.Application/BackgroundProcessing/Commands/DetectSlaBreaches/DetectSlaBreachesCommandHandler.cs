using System.Globalization;
using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Claims.Abstractions;
using ClaimsModule.Application.Common;
using ClaimsModule.Domain.Auditing;

namespace ClaimsModule.Application.BackgroundProcessing.Commands.DetectSlaBreaches;

public sealed class DetectSlaBreachesCommandHandler(
    IClaimQueries queries,
    IAuditLogService auditLog,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<DetectSlaBreachesCommand, int>
{
    private static readonly TimeSpan LockTimeout = TimeSpan.FromSeconds(30);

    public async Task<int> Handle(DetectSlaBreachesCommand command, CancellationToken cancellationToken)
    {
        var organisationId = currentUser.RequireOrganisationId();
        var resource = string.Create(CultureInfo.InvariantCulture, $"sla-monitoring:{organisationId:N}");
        if (!await unitOfWork.TryAcquireTransactionLockAsync(resource, LockTimeout, cancellationToken))
        {
            throw new InvalidOperationException($"Another SLA monitoring run holds {resource}; Hangfire will retry.");
        }

        var now = timeProvider.GetUtcNow();
        var candidates = await queries.FindSlaBreachCandidatesAsync(now - SlaPolicy.BreachAfter, now - SlaPolicy.RepeatAfter, cancellationToken);

        foreach (var claim in candidates)
        {
            auditLog.Append(new AuditRecord(
                organisationId,
                claim.ClaimId,
                AuditEventType.SlaBreachDetected,
                "Claim has not been updated in 48 hours",
                NewValue: new { claim.ClaimNumber, Status = claim.Status.ToString(), claim.LastUpdatedAt },
                OccurredAt: now));
        }

        if (candidates.Count > 0)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return candidates.Count;
    }
}

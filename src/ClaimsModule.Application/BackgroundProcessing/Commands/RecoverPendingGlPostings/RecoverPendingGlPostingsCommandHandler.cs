using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Claims.Abstractions;
using ClaimsModule.Application.Common;
using Microsoft.Extensions.Logging;

namespace ClaimsModule.Application.BackgroundProcessing.Commands.RecoverPendingGlPostings;

public sealed class RecoverPendingGlPostingsCommandHandler(
    IClaimQueries queries,
    ICurrentUser currentUser,
    IGlPostingScheduler scheduler,
    TimeProvider timeProvider,
    ILogger<RecoverPendingGlPostingsCommandHandler> logger) : ICommandHandler<RecoverPendingGlPostingsCommand, int>
{
    public async Task<int> Handle(RecoverPendingGlPostingsCommand command, CancellationToken cancellationToken)
    {
        var organisationId = currentUser.RequireOrganisationId();
        var stale = await queries.FindStalePendingPostingsAsync(timeProvider.GetUtcNow() - command.Threshold, cancellationToken);

        foreach (var posting in stale)
        {
            logger.LogWarning(
                "Re-enqueueing GL posting {IdempotencyKey} for claim {ClaimId}: still Pending since approval at {ApprovedAt}.",
                posting.IdempotencyKey,
                posting.ClaimId,
                posting.ApprovedAt);
            scheduler.SchedulePosting(new GlPostingRequest(organisationId, posting.ReserveTransactionId, posting.ClaimId, posting.IdempotencyKey));
        }

        return stale.Count;
    }
}

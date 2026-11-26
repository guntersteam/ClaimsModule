using System.Globalization;
using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Claims;
using ClaimsModule.Application.Common;
using ClaimsModule.Domain.Auditing;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Reserves;
using Microsoft.Extensions.Logging;

namespace ClaimsModule.Application.BackgroundProcessing;

public static class GeneralLedgerAccounts
{
    public const string Debit = "Change in Outstanding Reserves";
    public const string Credit = "Outstanding Loss Reserves";
}

// [S] §6.5, §12.1 GL posting. Idempotent: the key and the posting status are checked before any write; a concurrent
// duplicate loses on the component's row version and finds the transaction Posted on retry (BR-R-06).
public sealed record PostReserveToGeneralLedgerCommand(Guid ReserveTransactionId, Guid ClaimId, string IdempotencyKey, string? JobId) : ICommand<bool>;

public sealed class PostReserveToGeneralLedgerCommandHandler(
    IReserveComponentRepository components,
    ICurrentUser currentUser,
    IGeneralLedger generalLedger,
    TimeProvider timeProvider,
    IUnitOfWork unitOfWork,
    ILogger<PostReserveToGeneralLedgerCommandHandler> logger) : ICommandHandler<PostReserveToGeneralLedgerCommand, bool>
{
    public async Task<bool> Handle(PostReserveToGeneralLedgerCommand command, CancellationToken cancellationToken)
    {
        var component = await GlPostingTarget.LoadAsync(components, command.ReserveTransactionId, command.ClaimId, command.IdempotencyKey, cancellationToken);
        var transaction = component.GetTransaction(command.ReserveTransactionId);

        if (transaction.PostingStatus == PostingStatus.Posted)
        {
            logger.LogInformation("GL posting {IdempotencyKey} already posted; nothing to do.", command.IdempotencyKey);
            return false;
        }

        await generalLedger.PostAsync(
            new GlJournalEntry(
                currentUser.RequireOrganisationId(),
                component.ClaimId,
                transaction.Id,
                transaction.IdempotencyKey.Value,
                GeneralLedgerAccounts.Debit,
                GeneralLedgerAccounts.Credit,
                transaction.Amount.Amount),
            cancellationToken);

        component.MarkPosted(transaction.Id, command.JobId, timeProvider.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}

// [S] §12.1 failure handling: after all retries, PostingStatus = Failed and GL_POSTING_FAILED.
public sealed record MarkReservePostingFailedCommand(Guid ReserveTransactionId, Guid ClaimId, string IdempotencyKey, string? JobId, string FailureReason)
    : ICommand<bool>;

public sealed class MarkReservePostingFailedCommandHandler(
    IReserveComponentRepository components,
    TimeProvider timeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<MarkReservePostingFailedCommand, bool>
{
    public async Task<bool> Handle(MarkReservePostingFailedCommand command, CancellationToken cancellationToken)
    {
        var component = await GlPostingTarget.LoadAsync(components, command.ReserveTransactionId, command.ClaimId, command.IdempotencyKey, cancellationToken);
        if (!component.MarkPostingFailed(command.ReserveTransactionId, command.JobId, command.FailureReason, timeProvider.GetUtcNow()))
        {
            return false;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}

internal static class GlPostingTarget
{
    public static async Task<ReserveComponent> LoadAsync(
        IReserveComponentRepository components,
        Guid transactionId,
        Guid claimId,
        string idempotencyKey,
        CancellationToken cancellationToken)
    {
        var component = await components.GetByTransactionIdAsync(transactionId, cancellationToken)
            ?? throw new NotFoundException(nameof(ReserveTransaction), transactionId);

        var transaction = component.GetTransaction(transactionId);
        if (component.ClaimId != claimId || transaction.IdempotencyKey.Value != idempotencyKey)
        {
            throw new InvalidOperationException(
                $"GL posting request does not match reserve transaction {transactionId} (claim or idempotency key mismatch).");
        }

        return component;
    }
}

// Decision P3-2: re-enqueue effective postings left Pending (lost enqueue after commit). Never touches Failed postings.
public sealed record RecoverPendingGlPostingsCommand(TimeSpan Threshold) : ICommand<int>;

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

// [S] §12.2 SLA monitoring for one organisation (decision P3-1). Serialised per organisation by a transaction-scoped
// application lock; de-duplicated against the audit log (24 h). The claim row is never touched.
public sealed record DetectSlaBreachesCommand : ICommand<int>;

public static class SlaPolicy
{
    public static readonly TimeSpan BreachAfter = TimeSpan.FromHours(48);
    public static readonly TimeSpan RepeatAfter = TimeSpan.FromHours(24);
    public static readonly ClaimStatus[] MonitoredStatuses = [ClaimStatus.Draft, ClaimStatus.Open];
}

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

// Decision P3-3: Idempotency-Key records are kept for a limited time (default 24 h).
public sealed record PurgeIdempotencyRecordsCommand(TimeSpan Retention) : ICommand<int>;

public sealed class PurgeIdempotencyRecordsCommandHandler(
    IIdempotencyMaintenance maintenance,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : ICommandHandler<PurgeIdempotencyRecordsCommand, int>
{
    public Task<int> Handle(PurgeIdempotencyRecordsCommand command, CancellationToken cancellationToken) =>
        maintenance.PurgeAsync(currentUser.RequireOrganisationId(), timeProvider.GetUtcNow() - command.Retention, cancellationToken);
}

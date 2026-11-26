using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Reserves.Events;
using ClaimsModule.Domain.Shared;

namespace ClaimsModule.Domain.Reserves;

public sealed class ReserveComponent : AggregateRoot
{
    private readonly List<ReserveTransaction> _transactions = [];

    private ReserveComponent()
    {
    }

    private ReserveComponent(Guid id, Guid claimId, Guid organisationId, ReserveComponentType component)
        : base(id)
    {
        ClaimId = claimId;
        OrganisationId = organisationId;
        Component = component;
        CurrentAmount = Money.Zero;
        Status = ReserveComponentStatus.Active;
    }

    public Guid ClaimId { get; private set; }

    public Guid OrganisationId { get; private set; }

    public ReserveComponentType Component { get; private set; }

    public Money CurrentAmount { get; private set; }

    public ReserveComponentStatus Status { get; private set; }

    public string? Notes { get; private set; }

    public IReadOnlyCollection<ReserveTransaction> Transactions => _transactions.AsReadOnly();

    public bool HasPendingApproval => _transactions.Exists(t => t.IsPending);

    public bool HasEffectiveTransaction => _transactions.Exists(t => t.IsEffective);

    public bool IsRecovery => Component == ReserveComponentType.SubrogationRecoverable;

    public static ReserveComponent Open(Guid claimId, Guid organisationId, ReserveComponentType component)
    {
        if (!Enum.IsDefined(component))
        {
            throw new DomainException("RESERVE_COMPONENT", "ReserveComponent", "Invalid reserve component type.");
        }

        return new ReserveComponent(SequentialGuid.NewGuid(), claimId, organisationId, component);
    }

    // Decision Q-09: the request amount is always positive; SubrogationRecoverable mirrors the sign.
    public Money CalculateDelta(ReserveTransactionType transactionType, decimal? requestedAmount)
    {
        var sign = IsRecovery ? -1m : 1m;

        switch (transactionType)
        {
            case ReserveTransactionType.Add:
                return new Money(sign * RequirePositive(requestedAmount).Amount);

            case ReserveTransactionType.Adjust:
            {
                var delta = new Money(sign * RequirePositive(requestedAmount).Amount) - CurrentAmount;
                return delta.IsZero
                    ? throw new DomainException("RESERVE_NO_CHANGE", "ReserveAmount", "The adjustment does not change the reserve balance.")
                    : delta;
            }

            case ReserveTransactionType.Reverse:
                if (requestedAmount is not null)
                {
                    throw new DomainException("RESERVE_REVERSE_AMOUNT", "ReserveAmount", "A Reverse transaction must not specify an amount.");
                }

                return CurrentAmount.IsZero
                    ? throw new DomainException("RESERVE_NO_CHANGE", "ReserveAmount", "The reserve balance is already zero.")
                    : -CurrentAmount;

            default:
                throw new DomainException("RESERVE_TRANSACTION_TYPE", "TransactionType", "Invalid reserve transaction type.");
        }
    }

    public ReserveTransaction GetTransaction(Guid transactionId) =>
        _transactions.Find(t => t.Id == transactionId)
        ?? throw new DomainEntityNotFoundException(nameof(ReserveTransaction), transactionId);

    public bool ContainsTransaction(Guid transactionId) => _transactions.Exists(t => t.Id == transactionId);

    internal ReserveTransaction Submit(
        ReserveTransactionType transactionType,
        decimal? requestedAmount,
        string? changeReason,
        Actor submitter,
        bool requireManualApproval,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(submitter);
        EnsureActive();

        var reason = changeReason?.Trim();
        if (string.IsNullOrEmpty(reason) || reason.Length > ReserveTransaction.MaxChangeReasonLength)
        {
            throw new DomainException(
                "RESERVE_CHANGE_REASON",
                "ChangeReason",
                $"A change reason is required and must be at most {ReserveTransaction.MaxChangeReasonLength} characters.");
        }

        var delta = CalculateDelta(transactionType, requestedAmount);
        EnsureBalanceAllowed(CurrentAmount + delta);

        var sequence = _transactions.Count == 0 ? 1 : _transactions.Max(t => t.ChangeSequence) + 1;
        var transaction = ReserveTransaction.Create(this, sequence, transactionType, delta, reason, submitter.UserId);
        _transactions.Add(transaction);

        var autoApprove = transaction.RequiredAuthority == AuthorityLevel.Auto && !requireManualApproval;

        Raise(new ReserveTransactionSubmitted(
            ClaimId, OrganisationId, submitter.UserId, now, Id, transaction.Id, Component, transactionType, delta,
            transaction.RequiredAuthority, autoApprove ? ApprovalStatus.AutoApproved : ApprovalStatus.PendingApproval, reason));

        if (autoApprove)
        {
            var previous = CurrentAmount;
            ApplyEffective(transaction, ApprovalStatus.AutoApproved, approvedByUserId: null, now);
            Raise(new ReserveTransactionAutoApproved(
                ClaimId, OrganisationId, submitter.UserId, now, Id, transaction.Id, Component,
                delta, previous, CurrentAmount, transaction.IdempotencyKey.Value));
        }

        return transaction;
    }

    internal void Approve(Guid transactionId, Actor approver, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(approver);
        var transaction = GetPending(transactionId, "approved");
        EnsureCanDecide(transaction, approver);

        var previous = CurrentAmount;
        EnsureBalanceAllowed(previous + transaction.Amount);
        ApplyEffective(transaction, ApprovalStatus.Approved, approver.UserId, now);

        Raise(new ReserveTransactionApproved(
            ClaimId, OrganisationId, approver.UserId, now, Id, transaction.Id, Component,
            transaction.Amount, previous, CurrentAmount, transaction.IdempotencyKey.Value));
    }

    internal void Reject(Guid transactionId, Actor approver, string? reason, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(approver);
        var transaction = GetPending(transactionId, "rejected");
        EnsureCanDecide(transaction, approver);

        var rejectionReason = reason?.Trim();
        if (string.IsNullOrEmpty(rejectionReason) || rejectionReason.Length > ReserveTransaction.MaxRejectionReasonLength)
        {
            throw new DomainException(
                "RESERVE_REJECTION_REASON",
                "RejectionReason",
                $"A rejection reason is required and must be at most {ReserveTransaction.MaxRejectionReasonLength} characters.");
        }

        transaction.Reject(approver.UserId, rejectionReason, now);
        Raise(new ReserveTransactionRejected(
            ClaimId, OrganisationId, approver.UserId, now, Id, transaction.Id, Component, transaction.Amount, rejectionReason));
    }

    internal void Retract(Guid transactionId, Actor actor, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(actor);
        var transaction = GetPending(transactionId, "retracted");
        if (transaction.SubmittedByUserId != actor.UserId)
        {
            throw new DomainAuthorizationException("Only the submitter can retract a pending reserve transaction.");
        }

        transaction.Cancel();
        Raise(new ReserveTransactionRetracted(ClaimId, OrganisationId, actor.UserId, now, Id, transaction.Id, Component, transaction.Amount));
    }

    // Idempotent: a transaction that is already posted is left untouched (BR-R-06).
    public bool MarkPosted(Guid transactionId, string? jobId, DateTimeOffset now)
    {
        var transaction = GetTransaction(transactionId);
        if (transaction.PostingStatus == PostingStatus.Posted)
        {
            return false;
        }

        EnsurePostable(transaction);
        transaction.MarkPosted(jobId);
        MarkChanged();
        Raise(new ReserveTransactionPosted(
            ClaimId, OrganisationId, null, now, Id, transaction.Id, Component, transaction.Amount, transaction.IdempotencyKey.Value, jobId));
        return true;
    }

    public bool MarkPostingFailed(Guid transactionId, string? jobId, string failureReason, DateTimeOffset now)
    {
        var transaction = GetTransaction(transactionId);
        if (transaction.PostingStatus is PostingStatus.Posted or PostingStatus.Failed)
        {
            return false;
        }

        EnsurePostable(transaction);
        transaction.MarkPostingFailed(jobId);
        MarkChanged();
        Raise(new ReserveTransactionPostingFailed(
            ClaimId, OrganisationId, null, now, Id, transaction.Id, Component, transaction.Amount, transaction.IdempotencyKey.Value, jobId,
            string.IsNullOrWhiteSpace(failureReason) ? "Unknown failure." : failureReason));
        return true;
    }

    public void RetryPosting(Guid transactionId, Actor actor, string? previousFailureReason, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(actor);
        var transaction = GetTransaction(transactionId);
        if (transaction.PostingStatus != PostingStatus.Failed)
        {
            throw new DomainException(
                "POSTING_NOT_FAILED",
                "PostingStatus",
                $"Only failed GL postings can be retried (current status: {transaction.PostingStatus}).");
        }

        transaction.ResetFailedPosting();
        MarkChanged();
        Raise(new ReserveTransactionPostingRetried(
            ClaimId, OrganisationId, actor.UserId, now, Id, transaction.Id, Component, transaction.IdempotencyKey.Value, previousFailureReason));
    }

    private static Money RequirePositive(decimal? requestedAmount) =>
        requestedAmount is { } amount && amount > 0m
            ? new Money(amount)
            : throw new DomainException("BR-R-01", "ReserveAmount", ReserveRules.AmountMustBePositive);

    private static void EnsureCanDecide(ReserveTransaction transaction, Actor approver)
    {
        if (transaction.SubmittedByUserId == approver.UserId)
        {
            throw new DomainException("BR-R-03", "ReserveApproval", ReserveRules.SelfApprovalNotPermitted);
        }

        if (!ReserveAuthority.CanApprove(approver.Role, transaction.Amount))
        {
            throw new DomainException("BR-R-02", "ReserveApproval", ReserveRules.NoApprovalAuthority);
        }
    }

    private static void EnsurePostable(ReserveTransaction transaction)
    {
        if (!transaction.IsEffective)
        {
            throw new DomainException("RESERVE_NOT_EFFECTIVE", "PostingStatus", "Only approved reserve transactions can be posted to the general ledger.");
        }
    }

    private ReserveTransaction GetPending(Guid transactionId, string verb)
    {
        var transaction = GetTransaction(transactionId);
        return transaction.IsPending
            ? transaction
            : throw new DomainException(
                "RESERVE_NOT_PENDING",
                "ReserveApproval",
                $"Only reserve transactions pending approval can be {verb} (current status: {transaction.ApprovalStatus}).");
    }

    private void ApplyEffective(ReserveTransaction transaction, ApprovalStatus status, Guid? approvedByUserId, DateTimeOffset now)
    {
        transaction.MakeEffective(status, CurrentAmount, approvedByUserId, now);
        CurrentAmount = Money.Sum(_transactions.Where(t => t.IsEffective).Select(t => t.Amount));
    }

    private void EnsureActive()
    {
        if (Status != ReserveComponentStatus.Active)
        {
            throw new DomainException("RESERVE_COMPONENT_CLOSED", "ReserveComponent", $"The {Component} reserve component is closed.");
        }
    }

    private void EnsureBalanceAllowed(Money resultingBalance)
    {
        if (IsRecovery && resultingBalance.IsPositive)
        {
            throw new DomainException("RESERVE_BALANCE_SIGN", "ReserveAmount", "The SubrogationRecoverable reserve balance cannot become positive.");
        }

        if (!IsRecovery && resultingBalance.IsNegative)
        {
            throw new DomainException("RESERVE_BALANCE_SIGN", "ReserveAmount", $"The {Component} reserve balance cannot become negative.");
        }
    }
}

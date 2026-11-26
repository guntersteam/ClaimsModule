using System.Globalization;
using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Shared;

namespace ClaimsModule.Domain.Reserves;

public sealed record GlIdempotencyKey(string Value)
{
    public const int MaxLength = 200;

    public static GlIdempotencyKey For(Guid reserveComponentId, int changeSequence) =>
        new(string.Create(CultureInfo.InvariantCulture, $"Reserve:{reserveComponentId}:Change:{changeSequence}"));

    public override string ToString() => Value;
}

public sealed class ReserveTransaction : Entity
{
    public const int MaxChangeReasonLength = 500;
    public const int MaxRejectionReasonLength = 500;

    private ReserveTransaction()
    {
    }

    private ReserveTransaction(Guid id)
        : base(id)
    {
    }

    public Guid ReserveComponentId { get; private set; }

    public Guid ClaimId { get; private set; }

    public Guid OrganisationId { get; private set; }

    public int ChangeSequence { get; private set; }

    public ReserveTransactionType TransactionType { get; private set; }

    public Money Amount { get; private set; }

    public Money? PreviousBalance { get; private set; }

    public Money? NewBalance { get; private set; }

    public AuthorityLevel RequiredAuthority { get; private set; }

    public ApprovalStatus ApprovalStatus { get; private set; }

    public Guid? ApprovedByUserId { get; private set; }

    public DateTimeOffset? ApprovedAt { get; private set; }

    public Guid? RejectedByUserId { get; private set; }

    public DateTimeOffset? RejectedAt { get; private set; }

    public string? RejectionReason { get; private set; }

    public string ChangeReason { get; private set; } = string.Empty;

    public PostingStatus PostingStatus { get; private set; }

    public string? PostingJobId { get; private set; }

    public GlIdempotencyKey IdempotencyKey { get; private set; } = null!;

    public Guid SubmittedByUserId { get; private set; }

    public bool IsPending => ApprovalStatus == ApprovalStatus.PendingApproval;

    public bool IsEffective => ApprovalStatus is ApprovalStatus.AutoApproved or ApprovalStatus.Approved;

    internal static ReserveTransaction Create(
        ReserveComponent component,
        int changeSequence,
        ReserveTransactionType transactionType,
        Money delta,
        string changeReason,
        Guid submittedByUserId) =>
        new(SequentialGuid.NewGuid())
        {
            ReserveComponentId = component.Id,
            ClaimId = component.ClaimId,
            OrganisationId = component.OrganisationId,
            ChangeSequence = changeSequence,
            TransactionType = transactionType,
            Amount = delta,
            RequiredAuthority = ReserveAuthority.RequiredFor(delta),
            ApprovalStatus = ApprovalStatus.PendingApproval,
            ChangeReason = changeReason,
            PostingStatus = PostingStatus.Pending,
            IdempotencyKey = GlIdempotencyKey.For(component.Id, changeSequence),
            SubmittedByUserId = submittedByUserId,
        };

    internal void MakeEffective(ApprovalStatus status, Money previousBalance, Guid? approvedByUserId, DateTimeOffset now)
    {
        ApprovalStatus = status;
        PreviousBalance = previousBalance;
        NewBalance = previousBalance + Amount;
        ApprovedByUserId = approvedByUserId;
        ApprovedAt = now;
    }

    internal void Reject(Guid rejectedByUserId, string reason, DateTimeOffset now)
    {
        ApprovalStatus = ApprovalStatus.Rejected;
        RejectedByUserId = rejectedByUserId;
        RejectedAt = now;
        RejectionReason = reason;
        PostingStatus = PostingStatus.Cancelled;
    }

    internal void Cancel()
    {
        ApprovalStatus = ApprovalStatus.Cancelled;
        PostingStatus = PostingStatus.Cancelled;
    }

    internal void MarkPosted(string? jobId)
    {
        PostingStatus = PostingStatus.Posted;
        PostingJobId = jobId;
    }

    internal void MarkPostingFailed(string? jobId)
    {
        PostingStatus = PostingStatus.Failed;
        PostingJobId = jobId;
    }

    internal void ResetFailedPosting() => PostingStatus = PostingStatus.Pending;
}

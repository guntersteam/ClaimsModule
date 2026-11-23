using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Shared;

namespace ClaimsModule.Domain.Reserves;

public sealed record GlIdempotencyKey(string Value);

public sealed class ReserveTransaction : Entity
{
    private ReserveTransaction()
    {
    }

    public Guid ReserveComponentId { get; private set; }

    public Guid ClaimId { get; private set; }

    public Guid OrganisationId { get; private set; }

    public int ChangeSequence { get; private set; }

    public ReserveTransactionType TransactionType { get; private set; }

    public Money? RequestedAmount { get; private set; }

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

    public DateTimeOffset SubmittedAt { get; private set; }
}

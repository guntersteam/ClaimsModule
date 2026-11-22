using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Shared;

namespace ClaimsModule.Domain.Reserves;

/// <summary>Idempotency key of the GL posting: Reserve:{ReserveComponentId}:Change:{ChangeSequence} (BR-R-06, Q-45).</summary>
public sealed record GlIdempotencyKey(string Value);

/// <summary>
/// One immutable change to a reserve component (§6.6, §9.6 "ReserveHistory"). The monetary facts — delta, sequence,
/// submitter — never change; only the approval and GL posting workflow fields move (decision Q-46).
/// </summary>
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

    /// <summary>The positive amount from the request: Add amount or Adjust target; null for Reverse (decision Q-09).</summary>
    public Money? RequestedAmount { get; private set; }

    /// <summary>Signed delta applied to the balance once the transaction is effective.</summary>
    public Money Amount { get; private set; }

    /// <summary>Set when the transaction becomes effective (R-02); null while pending.</summary>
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

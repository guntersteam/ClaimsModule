using ClaimsModule.Domain.Reserves;

namespace ClaimsModule.Application.Reserves.Dtos;

public sealed record ReserveTransactionDto(
    Guid ReserveTransactionId,
    Guid ReserveComponentId,
    ReserveComponentType Component,
    int ChangeSequence,
    ReserveTransactionType TransactionType,
    decimal Amount,
    decimal? PreviousBalance,
    decimal? NewBalance,
    AuthorityLevel RequiredAuthority,
    ApprovalStatus ApprovalStatus,
    string ChangeReason,
    Guid SubmittedByUserId,
    DateTimeOffset SubmittedAt,
    Guid? ApprovedByUserId,
    DateTimeOffset? ApprovedAt,
    Guid? RejectedByUserId,
    DateTimeOffset? RejectedAt,
    string? RejectionReason,
    PostingStatus PostingStatus,
    string? PostingJobId);

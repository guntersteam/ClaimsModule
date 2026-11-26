using ClaimsModule.Application.Common;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Documents;
using ClaimsModule.Domain.Reserves;

namespace ClaimsModule.Application.Claims;

public sealed record ValidationIssueDto(
    Guid IssueId,
    string RuleCode,
    ValidationSeverity Severity,
    string Field,
    string Message,
    bool IsAcknowledged,
    DateTimeOffset? AcknowledgedAt,
    Guid? AcknowledgedByUserId);

public sealed record ClaimSummaryDto(
    Guid ClaimId,
    string ClaimNumber,
    string? PolicyNumber,
    string? ClientName,
    DateTimeOffset LossDate,
    string CauseOfLossCode,
    string? CauseOfLossName,
    ClaimStatus Status,
    Guid? AssignedHandlerId,
    string? AssignedHandlerName,
    DateTimeOffset ReportedDate,
    decimal TotalReserves,
    bool IsSlaBreached);

public sealed record LossEventDto(
    DateTimeOffset LossDate,
    string LossDescription,
    string? LossLocation,
    string CauseOfLossCode,
    string? CauseOfLossName,
    decimal? EstimatedLossAmount,
    DateTimeOffset ReportDate,
    string? PoliceReportNumber);

public sealed record PartyDto(
    Guid PartyId,
    PartyRole Role,
    PartyType PartyType,
    string? FirstName,
    string? LastName,
    string? CompanyName,
    string DisplayName,
    string? Email,
    string? Phone,
    string? Notes,
    bool IsActive);

public sealed record RiskObjectDto(
    Guid RiskObjectId,
    AssetType AssetType,
    string AssetDescription,
    string? DamageDescription,
    string? AssetReference,
    bool IsPrimary);

public sealed record ReserveComponentSummaryDto(
    Guid ReserveComponentId,
    ReserveComponentType Component,
    ReserveComponentStatus Status,
    decimal CurrentBalance,
    decimal PendingAmount);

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

public sealed record ClaimReservesDto(
    IReadOnlyList<ReserveComponentSummaryDto> Components,
    IReadOnlyList<ReserveTransactionDto> Transactions,
    decimal NetTotal);

public sealed record DocumentDto(
    Guid DocumentId,
    DocumentType DocumentType,
    string DocumentName,
    string ContentType,
    long FileSizeBytes,
    DateTimeOffset UploadedAt,
    Guid UploadedByUserId,
    string? Notes,
    Uri? DownloadUrl);

public sealed record StoredDocument(DocumentDto Document, string BlobPath);

public sealed record AuditEntryDto(
    Guid AuditLogId,
    string EventType,
    string Description,
    string? OldValue,
    string? NewValue,
    Guid? RelatedEntityId,
    string? RelatedEntityType,
    Guid CorrelationId,
    DateTimeOffset CreatedAt,
    Guid? CreatedByUserId);

public sealed record ClaimDetailDto(
    Guid ClaimId,
    string ClaimNumber,
    ClaimStatus Status,
    IReadOnlyList<ClaimStatus> ValidNextStatuses,
    ClaimSeverity? Severity,
    DateTimeOffset ReportedDate,
    Guid? PolicyId,
    string? PolicyNumber,
    string? ClientName,
    Guid? AssignedHandlerId,
    string? AssignedHandlerName,
    bool ReserveLimitOverride,
    DateTimeOffset? ClosedAt,
    string? ClosureReason,
    string? Notes,
    bool IsSlaBreached,
    LossEventDto LossEvent,
    IReadOnlyList<PartyDto> Parties,
    IReadOnlyList<RiskObjectDto> RiskObjects,
    IReadOnlyList<ValidationIssueDto> ValidationIssues,
    IReadOnlyList<ReserveComponentSummaryDto> Reserves,
    IReadOnlyList<DocumentDto> Documents,
    IReadOnlyList<AuditEntryDto> RecentAuditEntries);

public sealed record ClaimListFilter(
    IReadOnlyList<ClaimStatus> Statuses,
    DateTimeOffset? LossDateFrom,
    DateTimeOffset? LossDateTo,
    Guid? AssignedHandlerId,
    string? CauseOfLossCode,
    Guid? PolicyId,
    string? Search,
    int Page,
    int PageSize);

public sealed record SlaBreachCandidate(Guid ClaimId, string ClaimNumber, ClaimStatus Status, DateTimeOffset LastUpdatedAt);

public sealed record StalePosting(Guid ReserveTransactionId, Guid ClaimId, string IdempotencyKey, DateTimeOffset ApprovedAt);

// Read side of the Claims context. Every method is tenant-scoped through the persistence query filter.
public interface IClaimQueries
{
    Task<PagedResult<ClaimSummaryDto>> ListAsync(ClaimListFilter filter, DateTimeOffset now, CancellationToken cancellationToken = default);

    Task<ClaimDetailDto?> GetDetailAsync(Guid claimId, DateTimeOffset now, int recentAuditEntries, CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(Guid claimId, CancellationToken cancellationToken = default);

    Task<PagedResult<AuditEntryDto>> ListAuditAsync(Guid claimId, int page, int pageSize, CancellationToken cancellationToken = default);

    Task<ClaimReservesDto> GetReservesAsync(Guid claimId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StoredDocument>> ListDocumentsAsync(Guid claimId, CancellationToken cancellationToken = default);

    Task<string?> GetLastPostingFailureReasonAsync(Guid reserveTransactionId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SlaBreachCandidate>> FindSlaBreachCandidatesAsync(
        DateTimeOffset notUpdatedSince,
        DateTimeOffset noBreachLoggedSince,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StalePosting>> FindStalePendingPostingsAsync(DateTimeOffset approvedBefore, CancellationToken cancellationToken = default);
}

// The only cross-tenant read (decision P3-1): organisation ids for background-job fan-out. Never returns tenant data.
public interface IOrganisationQueries
{
    Task<IReadOnlyList<Guid>> ListOrganisationIdsAsync(CancellationToken cancellationToken = default);
}

public interface IIdempotencyMaintenance
{
    Task<int> PurgeAsync(Guid organisationId, DateTimeOffset olderThan, CancellationToken cancellationToken = default);
}

public static class ClaimMappings
{
    public static ValidationIssueDto ToDto(this ValidationIssue issue) =>
        new(issue.IssueId, issue.RuleCode, issue.Severity, issue.Field, issue.Message, issue.IsAcknowledged, issue.AcknowledgedAt, issue.AcknowledgedByUserId);

    public static PartyDto ToDto(this ClaimParty party) =>
        new(party.Id, party.Role, party.Name.PartyType, party.Name.FirstName, party.Name.LastName, party.Name.CompanyName,
            party.Name.DisplayName, party.Contact.Email, party.Contact.Phone, party.Notes, party.IsActive);

    public static ReserveTransactionDto ToDto(this ReserveTransaction t, ReserveComponentType component, DateTimeOffset submittedAt) =>
        new(t.Id, t.ReserveComponentId, component, t.ChangeSequence, t.TransactionType, t.Amount.Amount, t.PreviousBalance?.Amount,
            t.NewBalance?.Amount, t.RequiredAuthority, t.ApprovalStatus, t.ChangeReason, t.SubmittedByUserId, submittedAt,
            t.ApprovedByUserId, t.ApprovedAt, t.RejectedByUserId, t.RejectedAt, t.RejectionReason, t.PostingStatus, t.PostingJobId);
}

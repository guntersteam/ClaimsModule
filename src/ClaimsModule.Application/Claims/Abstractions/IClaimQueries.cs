using ClaimsModule.Application.Claims.Dtos;
using ClaimsModule.Application.Common;
using ClaimsModule.Application.Documents.Dtos;
using ClaimsModule.Application.Reserves.Dtos;

namespace ClaimsModule.Application.Claims.Abstractions;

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

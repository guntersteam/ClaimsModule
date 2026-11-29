using System.Text.Json;
using AutoMapper;
using AutoMapper.QueryableExtensions;
using ClaimsModule.Application.BackgroundProcessing;
using ClaimsModule.Application.Claims.Abstractions;
using ClaimsModule.Application.Claims.Dtos;
using ClaimsModule.Application.Claims.Mappings;
using ClaimsModule.Application.Common;
using ClaimsModule.Application.Documents.Dtos;
using ClaimsModule.Application.Reserves.Dtos;
using ClaimsModule.Domain.Auditing;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Persistence.Conventions;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Persistence.Queries;

internal sealed class ClaimQueries(ClaimsDbContext context, IMapper mapper) : IClaimQueries
{
    public async Task<PagedResult<ClaimSummaryDto>> ListAsync(ClaimListFilter filter, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        var query = Filter(filter);
        var total = await query.CountAsync(cancellationToken);

        var rows = await query
            .OrderByDescending(c => c.ReportedDate)
            .ThenByDescending(c => c.Id)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .Select(c => new
            {
                c.Id,
                c.Number,
                PolicyNumber = c.Policy!.PolicyNumber,
                ClientName = c.Policy!.ClientName,
                c.LossEvent.LossDate,
                c.LossEvent.CauseOfLossCode,
                CauseOfLossName = context.CauseOfLossCodes.Where(x => x.Code == c.LossEvent.CauseOfLossCode).Select(x => x.Name).FirstOrDefault(),
                c.Status,
                c.AssignedHandlerId,
                c.AssignedHandlerName,
                c.ReportedDate,
                LastUpdatedAt = EF.Property<DateTimeOffset?>(c, ShadowProperties.UpdatedAt) ?? EF.Property<DateTimeOffset>(c, ShadowProperties.CreatedAt),
            })
            .ToListAsync(cancellationToken);

        var totals = await ReserveTotalsAsync(rows.Select(r => r.Id).ToList(), cancellationToken);

        var items = rows.Select(r => new ClaimSummaryDto(
            r.Id,
            r.Number.Value,
            r.PolicyNumber,
            r.ClientName,
            r.LossDate,
            r.CauseOfLossCode,
            r.CauseOfLossName,
            r.Status,
            r.AssignedHandlerId,
            r.AssignedHandlerName,
            r.ReportedDate,
            totals.GetValueOrDefault(r.Id),
            IsSlaBreached(r.Status, r.LastUpdatedAt, now))).ToList();

        return new PagedResult<ClaimSummaryDto>(items, filter.Page, filter.PageSize, total);
    }

    public async Task<ClaimDetailDto?> GetDetailAsync(Guid claimId, DateTimeOffset now, int recentAuditEntries, CancellationToken cancellationToken = default)
    {
        var claim = await context.Claims
            .AsNoTracking()
            .Include(c => c.LossEvent)
            .Include(c => c.Parties)
            .Include(c => c.RiskObjects)
            .AsSplitQuery()
            .FirstOrDefaultAsync(c => c.Id == claimId, cancellationToken);

        if (claim is null)
        {
            return null;
        }

        var lastUpdatedAt = await context.Claims
            .Where(c => c.Id == claimId)
            .Select(c => EF.Property<DateTimeOffset?>(c, ShadowProperties.UpdatedAt) ?? EF.Property<DateTimeOffset>(c, ShadowProperties.CreatedAt))
            .SingleAsync(cancellationToken);

        var causeName = await context.CauseOfLossCodes
            .Where(c => c.Code == claim.LossEvent.CauseOfLossCode)
            .Select(c => c.Name)
            .FirstOrDefaultAsync(cancellationToken);

        var reserves = await GetReservesAsync(claimId, cancellationToken);
        var documents = await ListDocumentsAsync(claimId, cancellationToken);
        var audit = await ListAuditAsync(claimId, 1, recentAuditEntries, cancellationToken);
        var loss = claim.LossEvent;

        return new ClaimDetailDto(
            claim.Id,
            claim.Number.Value,
            claim.Status,
            claim.ValidNextStatuses,
            claim.Severity,
            claim.ReportedDate,
            claim.Policy?.PolicyId,
            claim.Policy?.PolicyNumber,
            claim.Policy?.ClientName,
            claim.AssignedHandlerId,
            claim.AssignedHandlerName,
            claim.ReserveLimitOverride,
            claim.ClosedAt,
            claim.ClosureReason,
            claim.Notes,
            IsSlaBreached(claim.Status, lastUpdatedAt, now),
            new LossEventDto(
                loss.LossDate, loss.LossDescription, loss.LossLocation, loss.CauseOfLossCode, causeName,
                loss.EstimatedLossAmount?.Amount, loss.ReportDate, loss.PoliceReportNumber),
            claim.Parties.Select(p => p.ToDto()).ToList(),
            claim.RiskObjects.Select(r => new RiskObjectDto(r.Id, r.AssetType, r.AssetDescription, r.DamageDescription, r.AssetReference, r.IsPrimary)).ToList(),
            claim.ValidationIssues.Select(i => i.ToDto()).ToList(),
            reserves.Components,
            documents.Select(d => d.Document).ToList(),
            audit.Items);
    }

    public Task<bool> ExistsAsync(Guid claimId, CancellationToken cancellationToken = default) =>
        context.Claims.AnyAsync(c => c.Id == claimId, cancellationToken);

    public async Task<PagedResult<AuditEntryDto>> ListAuditAsync(Guid claimId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = context.AuditLogEntries.AsNoTracking().Where(a => a.ClaimId == claimId);
        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(a => a.CreatedAt)
            .ThenByDescending(a => a.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ProjectTo<AuditEntryDto>(mapper.ConfigurationProvider)
            .ToListAsync(cancellationToken);

        return new PagedResult<AuditEntryDto>(items, page, pageSize, total);
    }

    public async Task<ClaimReservesDto> GetReservesAsync(Guid claimId, CancellationToken cancellationToken = default)
    {
        var components = await context.ReserveComponents.AsNoTracking().Where(c => c.ClaimId == claimId).ToListAsync(cancellationToken);
        var transactions = await context.Set<ReserveTransaction>()
            .AsNoTracking()
            .Where(t => t.ClaimId == claimId)
            .Select(t => new { Transaction = t, SubmittedAt = EF.Property<DateTimeOffset>(t, ShadowProperties.CreatedAt) })
            .ToListAsync(cancellationToken);

        var componentTypes = components.ToDictionary(c => c.Id, c => c.Component);
        var summaries = components
            .OrderBy(c => c.Component)
            .Select(c => new ReserveComponentSummaryDto(
                c.Id,
                c.Component,
                c.Status,
                c.CurrentAmount.Amount,
                transactions.Where(t => t.Transaction.ReserveComponentId == c.Id && t.Transaction.IsPending).Sum(t => t.Transaction.Amount.Amount)))
            .ToList();

        var history = transactions
            .OrderByDescending(t => t.SubmittedAt)
            .ThenByDescending(t => t.Transaction.ChangeSequence)
            .Select(t => t.Transaction.ToDto(componentTypes[t.Transaction.ReserveComponentId], t.SubmittedAt))
            .ToList();

        return new ClaimReservesDto(summaries, history, components.Sum(c => c.CurrentAmount.Amount));
    }

    public async Task<IReadOnlyList<StoredDocument>> ListDocumentsAsync(Guid claimId, CancellationToken cancellationToken = default)
    {
        var documents = await context.ClaimDocuments
            .AsNoTracking()
            .Where(d => d.ClaimId == claimId)
            .OrderByDescending(d => d.UploadedAt)
            .ToListAsync(cancellationToken);

        return documents
            .Select(d => new StoredDocument(
                new DocumentDto(d.Id, d.DocumentType, d.DocumentName, d.ContentType, d.FileSizeBytes, d.UploadedAt, d.UploadedByUserId, d.Notes, null),
                d.BlobPath,
                d.StorageProvider))
            .ToList();
    }

    public async Task<string?> GetLastPostingFailureReasonAsync(Guid reserveTransactionId, CancellationToken cancellationToken = default)
    {
        var newValue = await context.AuditLogEntries
            .AsNoTracking()
            .Where(a => a.RelatedEntityId == reserveTransactionId && a.EventType == AuditEventType.GlPostingFailed)
            .OrderByDescending(a => a.CreatedAt)
            .Select(a => a.NewValue)
            .FirstOrDefaultAsync(cancellationToken);

        if (newValue is null)
        {
            return null;
        }

        using var json = JsonDocument.Parse(newValue);
        return json.RootElement.TryGetProperty("failureReason", out var reason) ? reason.GetString() : null;
    }

    public async Task<IReadOnlyList<SlaBreachCandidate>> FindSlaBreachCandidatesAsync(
        DateTimeOffset notUpdatedSince,
        DateTimeOffset noBreachLoggedSince,
        CancellationToken cancellationToken = default)
    {
        var statuses = SlaPolicy.MonitoredStatuses;
        var rows = await context.Claims
            .AsNoTracking()
            .Where(c => statuses.Contains(c.Status))
            .Select(c => new
            {
                c.Id,
                c.Number,
                c.Status,
                LastUpdatedAt = EF.Property<DateTimeOffset?>(c, ShadowProperties.UpdatedAt) ?? EF.Property<DateTimeOffset>(c, ShadowProperties.CreatedAt),
            })
            .Where(c => c.LastUpdatedAt < notUpdatedSince)
            .Where(c => !context.AuditLogEntries.Any(a =>
                a.ClaimId == c.Id && a.EventType == AuditEventType.SlaBreachDetected && a.CreatedAt >= noBreachLoggedSince))
            .ToListAsync(cancellationToken);

        return rows.Select(r => new SlaBreachCandidate(r.Id, r.Number.Value, r.Status, r.LastUpdatedAt)).ToList();
    }

    public async Task<IReadOnlyList<StalePosting>> FindStalePendingPostingsAsync(DateTimeOffset approvedBefore, CancellationToken cancellationToken = default)
    {
        var rows = await context.Set<ReserveTransaction>()
            .AsNoTracking()
            .Where(t => t.PostingStatus == PostingStatus.Pending
                        && (t.ApprovalStatus == ApprovalStatus.Approved || t.ApprovalStatus == ApprovalStatus.AutoApproved)
                        && t.ApprovedAt < approvedBefore)
            .Select(t => new { t.Id, t.ClaimId, t.IdempotencyKey, t.ApprovedAt })
            .ToListAsync(cancellationToken);

        return rows.Select(r => new StalePosting(r.Id, r.ClaimId, r.IdempotencyKey.Value, r.ApprovedAt!.Value)).ToList();
    }

    private static bool IsSlaBreached(ClaimStatus status, DateTimeOffset lastUpdatedAt, DateTimeOffset now) =>
        SlaPolicy.MonitoredStatuses.Contains(status) && lastUpdatedAt < now - SlaPolicy.BreachAfter;

    private static string LikePattern(string term) =>
        "%" + term.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal)
            .Replace("[", "\\[", StringComparison.Ordinal) + "%";

    private IQueryable<Claim> Filter(ClaimListFilter filter)
    {
        IQueryable<Claim> query = filter.Search is { } search
            ? context.Claims.FromSql(
                $"SELECT * FROM [Claims] WHERE [ClaimNumber] LIKE {LikePattern(search)} ESCAPE '\\' OR [ClientName] LIKE {LikePattern(search)} ESCAPE '\\'")
            : context.Claims;

        query = query.AsNoTracking();

        if (filter.Statuses.Count > 0)
        {
            var statuses = filter.Statuses.ToList();
            query = query.Where(c => statuses.Contains(c.Status));
        }

        if (filter.LossDateFrom is { } from)
        {
            query = query.Where(c => c.LossEvent.LossDate >= from);
        }

        if (filter.LossDateTo is { } to)
        {
            query = query.Where(c => c.LossEvent.LossDate <= to);
        }

        if (filter.AssignedHandlerId is { } handlerId)
        {
            query = query.Where(c => c.AssignedHandlerId == handlerId);
        }

        if (filter.CauseOfLossCode is { } code)
        {
            query = query.Where(c => c.LossEvent.CauseOfLossCode == code);
        }

        if (filter.PolicyId is { } policyId)
        {
            query = query.Where(c => c.Policy!.PolicyId == policyId);
        }

        return query;
    }

    private async Task<Dictionary<Guid, decimal>> ReserveTotalsAsync(List<Guid> claimIds, CancellationToken cancellationToken)
    {
        if (claimIds.Count == 0)
        {
            return [];
        }

        var components = await context.ReserveComponents
            .AsNoTracking()
            .Where(c => claimIds.Contains(c.ClaimId))
            .Select(c => new { c.ClaimId, c.CurrentAmount })
            .ToListAsync(cancellationToken);

        return components.GroupBy(c => c.ClaimId).ToDictionary(g => g.Key, g => g.Sum(c => c.CurrentAmount.Amount));
    }
}

using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Claims.Dtos;
using ClaimsModule.Application.Common;

namespace ClaimsModule.Application.Claims.Queries.ListClaimAuditEntries;

public sealed record ListClaimAuditEntriesQuery(Guid ClaimId, int? Page, int? PageSize) : IQuery<PagedResult<AuditEntryDto>>;

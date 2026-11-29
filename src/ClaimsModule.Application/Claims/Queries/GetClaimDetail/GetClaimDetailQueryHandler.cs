using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Claims.Abstractions;
using ClaimsModule.Application.Claims.Dtos;
using ClaimsModule.Application.Common;
using ClaimsModule.Domain.Claims;

namespace ClaimsModule.Application.Claims.Queries.GetClaimDetail;

public sealed class GetClaimDetailQueryHandler(IClaimQueries queries, TimeProvider timeProvider)
    : IQueryHandler<GetClaimDetailQuery, ClaimDetailDto>
{
    public const int RecentAuditEntries = 10;

    public async Task<ClaimDetailDto> Handle(GetClaimDetailQuery query, CancellationToken cancellationToken) =>
        await queries.GetDetailAsync(query.ClaimId, timeProvider.GetUtcNow(), RecentAuditEntries, cancellationToken)
        ?? throw new NotFoundException(nameof(Claim), query.ClaimId);
}

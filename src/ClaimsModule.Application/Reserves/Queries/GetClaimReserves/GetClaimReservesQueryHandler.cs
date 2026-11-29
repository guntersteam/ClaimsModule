using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Claims.Abstractions;
using ClaimsModule.Application.Common;
using ClaimsModule.Application.Reserves.Dtos;
using ClaimsModule.Domain.Claims;

namespace ClaimsModule.Application.Reserves.Queries.GetClaimReserves;

public sealed class GetClaimReservesQueryHandler(IClaimQueries queries) : IQueryHandler<GetClaimReservesQuery, ClaimReservesDto>
{
    public async Task<ClaimReservesDto> Handle(GetClaimReservesQuery query, CancellationToken cancellationToken)
    {
        if (!await queries.ExistsAsync(query.ClaimId, cancellationToken))
        {
            throw new NotFoundException(nameof(Claim), query.ClaimId);
        }

        return await queries.GetReservesAsync(query.ClaimId, cancellationToken);
    }
}

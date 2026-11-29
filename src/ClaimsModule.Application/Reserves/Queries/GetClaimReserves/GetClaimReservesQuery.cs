using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Reserves.Dtos;

namespace ClaimsModule.Application.Reserves.Queries.GetClaimReserves;

public sealed record GetClaimReservesQuery(Guid ClaimId) : IQuery<ClaimReservesDto>;

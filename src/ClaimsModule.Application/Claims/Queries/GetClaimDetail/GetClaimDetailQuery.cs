using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Claims.Dtos;

namespace ClaimsModule.Application.Claims.Queries.GetClaimDetail;

public sealed record GetClaimDetailQuery(Guid ClaimId) : IQuery<ClaimDetailDto>;

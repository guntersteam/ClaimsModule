using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.ReferenceData.Dtos;

namespace ClaimsModule.Application.ReferenceData.Queries.ListClaimStatuses;

public sealed record ListClaimStatusesQuery : IQuery<IReadOnlyList<ClaimStatusDto>>;

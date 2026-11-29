using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.ReferenceData.Dtos;

namespace ClaimsModule.Application.ReferenceData.Queries.GetReserveAuthorityThresholds;

public sealed record GetReserveAuthorityThresholdsQuery : IQuery<ReserveAuthorityThresholdsDto>;

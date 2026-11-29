using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.ReferenceData.Dtos;
using ClaimsModule.Domain.ReferenceData;

namespace ClaimsModule.Application.ReferenceData.Queries.ListCauseOfLossCodes;

public sealed record ListCauseOfLossCodesQuery(PerilCategory? PerilCategory) : IQuery<IReadOnlyList<CauseOfLossCodeDto>>;

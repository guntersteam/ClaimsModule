using ClaimsModule.Domain.ReferenceData;

namespace ClaimsModule.Application.ReferenceData.Dtos;

public sealed record CauseOfLossCodeDto(string Code, string Name, PerilCategory PerilCategory, int SortOrder);

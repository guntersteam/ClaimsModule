using ClaimsModule.Domain.Policies;

namespace ClaimsModule.Application.ReferenceData.Dtos;

public sealed record PolicyDto(
    Guid PolicyId,
    string PolicyNumber,
    string ClientName,
    DateOnly EffectiveDate,
    DateOnly ExpirationDate,
    PolicyStatus Status,
    IReadOnlyList<string> CoverageTypes);

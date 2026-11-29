using ClaimsModule.Domain.Claims;

namespace ClaimsModule.Application.Claims.Dtos;

public sealed record RiskObjectDto(
    Guid RiskObjectId,
    AssetType AssetType,
    string AssetDescription,
    string? DamageDescription,
    string? AssetReference,
    bool IsPrimary);

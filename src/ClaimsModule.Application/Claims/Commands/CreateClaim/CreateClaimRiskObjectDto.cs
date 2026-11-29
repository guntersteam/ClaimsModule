using ClaimsModule.Domain.Claims;

namespace ClaimsModule.Application.Claims.Commands.CreateClaim;

public sealed record CreateClaimRiskObjectDto(
    AssetType AssetType,
    string AssetDescription,
    string? DamageDescription,
    string? AssetReference,
    bool IsPrimary);

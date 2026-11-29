namespace ClaimsModule.Domain.Claims;

public sealed record NewRiskObject(
    AssetType AssetType,
    string AssetDescription,
    string? DamageDescription,
    string? AssetReference,
    bool IsPrimary);

using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Claims;

public sealed record NewRiskObject(
    AssetType AssetType,
    string AssetDescription,
    string? DamageDescription,
    string? AssetReference,
    bool IsPrimary);

public sealed class ClaimRiskObject : Entity
{
    public const int MaxAssetDescriptionLength = 500;
    public const int MaxAssetReferenceLength = 255;

    private ClaimRiskObject()
    {
    }

    internal ClaimRiskObject(Guid claimId, Guid organisationId, NewRiskObject data)
        : base(SequentialGuid.NewGuid())
    {
        if (!Enum.IsDefined(data.AssetType))
        {
            throw new DomainException("ASSET_TYPE", "AssetType", "Invalid asset type.");
        }

        var description = data.AssetDescription?.Trim();
        if (string.IsNullOrEmpty(description) || description.Length > MaxAssetDescriptionLength)
        {
            throw new DomainException(
                "ASSET_DESCRIPTION",
                "AssetDescription",
                $"Asset description is required and must be at most {MaxAssetDescriptionLength} characters.");
        }

        var reference = string.IsNullOrWhiteSpace(data.AssetReference) ? null : data.AssetReference.Trim();
        if (reference is { Length: > MaxAssetReferenceLength })
        {
            throw new DomainException("ASSET_REFERENCE", "AssetReference", $"Asset reference must be at most {MaxAssetReferenceLength} characters.");
        }

        ClaimId = claimId;
        OrganisationId = organisationId;
        AssetType = data.AssetType;
        AssetDescription = description;
        DamageDescription = string.IsNullOrWhiteSpace(data.DamageDescription) ? null : data.DamageDescription.Trim();
        AssetReference = reference;
        IsPrimary = data.IsPrimary;
    }

    public Guid ClaimId { get; private set; }

    public Guid OrganisationId { get; private set; }

    public AssetType AssetType { get; private set; }

    public string AssetDescription { get; private set; } = string.Empty;

    public string? DamageDescription { get; private set; }

    public string? AssetReference { get; private set; }

    public bool IsPrimary { get; private set; }
}

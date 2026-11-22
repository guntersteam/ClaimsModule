using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Claims;

/// <summary>An asset affected by the loss (§9.4). Part of the Claim aggregate.</summary>
public sealed class ClaimRiskObject : Entity
{
    private ClaimRiskObject()
    {
    }

    public Guid ClaimId { get; private set; }

    public Guid OrganisationId { get; private set; }

    public AssetType AssetType { get; private set; }

    public string AssetDescription { get; private set; } = string.Empty;

    public string? DamageDescription { get; private set; }

    public string? AssetReference { get; private set; }

    public bool IsPrimary { get; private set; }
}

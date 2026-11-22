using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Claims;

/// <summary>A person or organisation involved in the claim (§9.3). Soft-removed via <see cref="IsActive"/>.</summary>
public sealed class ClaimParty : Entity
{
    private ClaimParty()
    {
    }

    public Guid ClaimId { get; private set; }

    public Guid OrganisationId { get; private set; }

    public PartyRole Role { get; private set; }

    public PartyName Name { get; private set; } = null!;

    public ContactDetails Contact { get; private set; } = null!;

    public string? Notes { get; private set; }

    public bool IsActive { get; private set; }
}

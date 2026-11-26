using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Claims;

public sealed record NewClaimParty(PartyRole Role, PartyName Name, ContactDetails Contact, string? Notes);

public sealed class ClaimParty : Entity
{
    private ClaimParty()
    {
    }

    internal ClaimParty(Guid claimId, Guid organisationId, NewClaimParty data)
        : base(SequentialGuid.NewGuid())
    {
        if (!Enum.IsDefined(data.Role))
        {
            throw new DomainException("PARTY_ROLE", "PartyRole", "Invalid party role.");
        }

        ClaimId = claimId;
        OrganisationId = organisationId;
        Role = data.Role;
        Name = data.Name ?? throw new ArgumentNullException(nameof(data), "Party name is required.");
        Contact = data.Contact ?? ContactDetails.None;
        Notes = string.IsNullOrWhiteSpace(data.Notes) ? null : data.Notes.Trim();
        IsActive = true;
    }

    public Guid ClaimId { get; private set; }

    public Guid OrganisationId { get; private set; }

    public PartyRole Role { get; private set; }

    public PartyName Name { get; private set; } = null!;

    public ContactDetails Contact { get; private set; } = null!;

    public string? Notes { get; private set; }

    public bool IsActive { get; private set; }

    public bool IsActiveClaimant => IsActive && Role == PartyRole.Claimant;

    internal void Deactivate() => IsActive = false;
}

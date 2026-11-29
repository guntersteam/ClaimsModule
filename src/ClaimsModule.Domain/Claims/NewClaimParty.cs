namespace ClaimsModule.Domain.Claims;

public sealed record NewClaimParty(PartyRole Role, PartyName Name, ContactDetails Contact, string? Notes);

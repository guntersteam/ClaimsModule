using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Policies;
using ClaimsModule.Domain.ReferenceData;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Shared;

namespace ClaimsModule.Domain.UnitTests;

internal static class TestData
{
    public static readonly DateTimeOffset Now = new(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);
    public static readonly Guid OrganisationId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    public static readonly Actor Handler = new(Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001"), UserRole.Handler, "Hannah Handler");
    public static readonly Actor OtherHandler = new(Guid.Parse("aaaaaaaa-0000-0000-0000-000000000004"), UserRole.Handler, "Oscar Other");
    public static readonly Actor Supervisor = new(Guid.Parse("aaaaaaaa-0000-0000-0000-000000000002"), UserRole.Supervisor, "Sam Supervisor");
    public static readonly Actor Manager = new(Guid.Parse("aaaaaaaa-0000-0000-0000-000000000003"), UserRole.Manager, "Mia Manager");

    public static readonly Policy Policy = Policies.Policy.Register(
        Guid.Parse("22222222-2222-2222-2222-222222222222"),
        OrganisationId,
        "POL-2024-001001",
        "Meridian Transport LLC",
        new PolicyPeriod(new DateOnly(2024, 1, 1), new DateOnly(2026, 12, 31)),
        PolicyStatus.Active,
        ["Vehicle", "Cargo"]);

    public static readonly Policy ExpiredPolicy = Policies.Policy.Register(
        Guid.Parse("33333333-3333-3333-3333-333333333333"),
        OrganisationId,
        "POL-2023-000099",
        "Archived Corp",
        new PolicyPeriod(new DateOnly(2020, 1, 1), new DateOnly(2021, 12, 31)),
        PolicyStatus.Expired,
        ["Property"]);

    public static readonly CauseOfLossCode Fire =
        CauseOfLossCode.Create(Guid.NewGuid(), "COL-FIRE", "Fire", PerilCategory.Property, isActive: true, sortOrder: 1);

    public static LossDetails Loss(DateTimeOffset? lossDate = null, string? description = null) =>
        new(lossDate ?? Now.AddDays(-2), description ?? "Fire in the warehouse destroyed stored goods.", "Main street 1", "COL-FIRE", new Money(25_000m), null);

    public static NewClaimParty Claimant() =>
        new(PartyRole.Claimant, PartyName.Person("Jane", "Doe"), ContactDetails.Create("jane@example.com", null), null);

    public static NewClaimParty Witness() =>
        new(PartyRole.Witness, PartyName.Company("Acme Ltd"), ContactDetails.None, null);

    public static NewRiskObject Vehicle(bool primary = true) =>
        new(AssetType.Vehicle, "Delivery truck", "Burnt cabin", "VIN123", primary);

    public static Claim DraftClaim(Policy? policy = null, bool withPolicy = true, NewClaimParty[]? parties = null, NewRiskObject[]? riskObjects = null) =>
        Claim.Fnol(
            OrganisationId,
            ClaimNumber.Create(2026, 1),
            withPolicy ? (policy ?? Policy).ToReference() : null,
            Loss(),
            parties ?? [Claimant()],
            riskObjects ?? [Vehicle()],
            notes: null,
            Handler,
            Now);

    public static Claim OpenClaim(bool withPolicy = true)
    {
        var claim = DraftClaim(withPolicy: withPolicy);
        claim.Open(Handler, [], Now);
        claim.DequeueDomainEvents();
        return claim;
    }

    public static ReservePosition Position(bool any = false, bool pending = false, bool approved = false, bool nonZero = false, decimal net = 0m) =>
        new(any || pending || approved, pending, approved, nonZero, new Money(net));
}

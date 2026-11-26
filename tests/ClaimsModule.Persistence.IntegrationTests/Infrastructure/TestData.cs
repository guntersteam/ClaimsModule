using System.Reflection;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Documents;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Reserves.Services;
using ClaimsModule.Domain.Shared;

namespace ClaimsModule.Persistence.IntegrationTests.Infrastructure;

// Test aggregates are built through the domain factories and behaviour (decision DB-Q12 follow-up).
internal static class TestData
{
    public static readonly DateTimeOffset Now = new(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);
    public static readonly Actor Handler = new(Guid.Parse("a1f5c1d2-0000-4000-8000-000000000001"), UserRole.Handler, "Hannah Handler");

    private static int _claimSequence;

    public static PolicyReference SeededPolicy { get; } =
        new(Guid.Parse("8d2f6b1a-0c4e-4f3a-9b1d-000000001001"), "POL-2024-001001", "Meridian Transport LLC");

    public static Claim Claim(Guid organisationId, string? claimNumber = null, string causeOfLossCode = "COL-FIRE", PolicyReference? policy = null)
    {
        var number = claimNumber is null ? ClaimNumber.Create(2026, Interlocked.Increment(ref _claimSequence)) : new ClaimNumber(claimNumber);
        var claim = Domain.Claims.Claim.Fnol(
            organisationId,
            number,
            policy,
            new LossDetails(Now.AddDays(-2), "Fire in the warehouse destroyed stored goods.", "Main street 1", causeOfLossCode, new Money(25_000.1234m), "PR-1"),
            [new NewClaimParty(PartyRole.Claimant, PartyName.Person("Jane", "Doe"), ContactDetails.Create("jane@example.com", null), null)],
            [new NewRiskObject(AssetType.Equipment, "Forklift", null, null, IsPrimary: true)],
            notes: null,
            Handler,
            Now);

        claim.RecordValidationResult(policy is null ? [ClaimRules.NoPolicyLinked] : [], Handler.UserId, Now);
        return claim;
    }

    public static ReserveSubmission Submit(Claim claim, IReadOnlyCollection<ReserveComponent> components, ReserveComponentType type, decimal amount, Actor? submitter = null) =>
        new ReservingService().Submit(claim, components, type, ReserveTransactionType.Add, amount, "Reserve change", submitter ?? Handler, Now);

    public static ClaimDocument Document(Claim claim) =>
        ClaimDocument.Upload(claim, DocumentType.PoliceReport, "report.pdf", "application/pdf", 1024, null, Handler, Now);
}

// Creates states the domain forbids, only to prove that the database constraints reject them as a second line of defence.
internal static class DomainBypass
{
    public static void AddSecondPrimaryRiskObject(Claim claim)
    {
        var riskObject = (ClaimRiskObject)Activator.CreateInstance(
            typeof(ClaimRiskObject),
            BindingFlags.Instance | BindingFlags.NonPublic,
            binder: null,
            [claim.Id, claim.OrganisationId, new NewRiskObject(AssetType.Vehicle, "Truck", null, null, IsPrimary: true)],
            culture: null)!;
        ((List<ClaimRiskObject>)typeof(Claim).GetField("_riskObjects", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(claim)!).Add(riskObject);
    }

    public static void Set(object target, string propertyName, object? value)
    {
        for (var type = target.GetType(); type is not null; type = type.BaseType)
        {
            var property = type.GetProperty(propertyName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            if (property?.SetMethod is not null)
            {
                property.SetValue(target, value);
                return;
            }
        }

        throw new InvalidOperationException($"No settable property {target.GetType().Name}.{propertyName}.");
    }
}

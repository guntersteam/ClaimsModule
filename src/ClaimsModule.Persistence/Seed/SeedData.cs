using System.Globalization;
using ClaimsModule.Domain.Policies;
using ClaimsModule.Domain.ReferenceData;

namespace ClaimsModule.Persistence.Seed;

// Migration-time seed data (spec §5.5, §5.6, §15.4). Anonymous objects allow seeding shadow audit columns.
public static class SeedData
{
    public static readonly Guid DefaultOrganisationId = Guid.Parse("5f0c8a3e-0d7b-4a43-9a52-1c3f7e2b9d10");

    private static readonly DateTimeOffset SeededAt = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly SeedPolicy[] PolicyRows =
    [
        new("8d2f6b1a-0c4e-4f3a-9b1d-000000001001", "POL-2024-001001", "Meridian Transport LLC", "2024-01-01", "2026-12-31", PolicyStatus.Active, ["Vehicle", "Cargo"]),
        new("8d2f6b1a-0c4e-4f3a-9b1d-000000001002", "POL-2024-001002", "Harborview Properties Inc", "2024-06-01", "2026-05-31", PolicyStatus.Expired, ["Property", "Liability"]),
        new("8d2f6b1a-0c4e-4f3a-9b1d-000000002001", "POL-2025-002001", "Coastal Builders Group", "2025-03-01", "2027-02-28", PolicyStatus.Active, ["Property", "Equipment"]),
        new("8d2f6b1a-0c4e-4f3a-9b1d-000000002002", "POL-2025-002002", "Stanton Medical Group", "2025-01-01", "2026-12-31", PolicyStatus.Active, ["Liability", "Vehicle"]),
        new("8d2f6b1a-0c4e-4f3a-9b1d-000000000099", "POL-2023-000099", "Archived Corp", "2020-01-01", "2021-12-31", PolicyStatus.Expired, ["Property"]),
    ];

    internal static object[] Policies() =>
        PolicyRows.Select(p => (object)new
        {
            Id = Guid.Parse(p.Id),
            OrganisationId = DefaultOrganisationId,
            p.PolicyNumber,
            p.ClientName,
            p.Status,
            CoverageTypes = (IReadOnlyList<string>)p.CoverageTypes,
            CreatedAt = SeededAt,
            IsDeleted = false,
        }).ToArray();

    internal static object[] PolicyPeriods() =>
        PolicyRows.Select(p => (object)new
        {
            PolicyId = Guid.Parse(p.Id),
            EffectiveDate = DateOnly.Parse(p.EffectiveDate, CultureInfo.InvariantCulture),
            ExpirationDate = DateOnly.Parse(p.ExpirationDate, CultureInfo.InvariantCulture),
        }).ToArray();

    internal static object[] CauseOfLossCodes() =>
    [
        Cause("c01d0000-0000-4000-8000-000000000001", "COL-FIRE", "Fire", PerilCategory.Property, 10),
        Cause("c01d0000-0000-4000-8000-000000000002", "COL-FLOOD", "Flood", PerilCategory.Weather, 20),
        Cause("c01d0000-0000-4000-8000-000000000003", "COL-THEFT", "Theft", PerilCategory.Crime, 30),
        Cause("c01d0000-0000-4000-8000-000000000004", "COL-VEH-COL", "Vehicle Collision", PerilCategory.Auto, 40),
        Cause("c01d0000-0000-4000-8000-000000000005", "COL-VEH-COMP", "Vehicle Comprehensive", PerilCategory.Auto, 50),
        Cause("c01d0000-0000-4000-8000-000000000006", "COL-LIAB", "Third Party Liability", PerilCategory.Liability, 60),
        Cause("c01d0000-0000-4000-8000-000000000007", "COL-EQUIP", "Equipment Breakdown", PerilCategory.Equipment, 70),
        Cause("c01d0000-0000-4000-8000-000000000008", "COL-WIND", "Wind / Storm", PerilCategory.Weather, 80),
        Cause("c01d0000-0000-4000-8000-000000000009", "COL-INJURY", "Bodily Injury", PerilCategory.Liability, 90),
        Cause("c01d0000-0000-4000-8000-000000000010", "COL-OTHER", "Other / Unknown", PerilCategory.General, 100),
    ];

    private static object Cause(string id, string code, string name, PerilCategory category, int sortOrder) =>
        new
        {
            Id = Guid.Parse(id),
            Code = code,
            Name = name,
            PerilCategory = category,
            IsActive = true,
            SortOrder = sortOrder,
            CreatedAt = SeededAt,
            IsDeleted = false,
        };

    private sealed record SeedPolicy(
        string Id,
        string PolicyNumber,
        string ClientName,
        string EffectiveDate,
        string ExpirationDate,
        PolicyStatus Status,
        string[] CoverageTypes);
}

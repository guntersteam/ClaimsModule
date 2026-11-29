using ClaimsModule.Persistence.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Persistence.IntegrationTests;

[Collection(DatabaseCollection.Name)]
public class SchemaTests(DatabaseFixture db)
{
    [Fact]
    public async Task Migrations_are_fully_applied()
    {
        await using var context = db.CreateContext(TestUser.For(DatabaseFixture.SeededOrganisationId));

        Assert.Empty(await context.Database.GetPendingMigrationsAsync());
        var applied = (await context.Database.GetAppliedMigrationsAsync()).ToList();
        Assert.Equal(3, applied.Count);
        Assert.EndsWith("_InitialSchema", applied[0], StringComparison.Ordinal);
        Assert.EndsWith("_BackendApplication", applied[1], StringComparison.Ordinal);
        Assert.EndsWith("_DocumentStorageProvider", applied[2], StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Policies")]
    [InlineData("Claims")]
    [InlineData("LossEvents")]
    [InlineData("ClaimParties")]
    [InlineData("ClaimRiskObjects")]
    [InlineData("ClaimReserveComponents")]
    [InlineData("ReserveHistory")]
    [InlineData("ClaimDocuments")]
    [InlineData("ClaimAuditLogs")]
    [InlineData("CauseOfLossCodes")]
    [InlineData("ClaimNumberSequences")]
    [InlineData("IdempotencyRecords")]
    public async Task Table_exists(string table) =>
        Assert.Equal(1, await db.ScalarAsync<int>($"SELECT COUNT(*) FROM sys.tables WHERE name = '{table}'"));

    [Fact]
    public async Task BaseTable_is_a_convention_not_a_table() =>
        Assert.Equal(0, await db.ScalarAsync<int>("SELECT COUNT(*) FROM sys.tables WHERE name = 'BaseTable'"));

    [Theory]
    [InlineData("Policies")]
    [InlineData("Claims")]
    [InlineData("LossEvents")]
    [InlineData("ClaimParties")]
    [InlineData("ClaimRiskObjects")]
    [InlineData("ClaimReserveComponents")]
    [InlineData("ReserveHistory")]
    [InlineData("ClaimDocuments")]
    [InlineData("ClaimAuditLogs")]
    public async Task Business_tables_have_a_non_nullable_organisation_id(string table) =>
        Assert.Equal(0, await db.ScalarAsync<int>(
            $"SELECT CAST(is_nullable AS int) FROM sys.columns WHERE object_id = OBJECT_ID('{table}') AND name = 'OrganisationId'"));

    [Theory]
    [InlineData("Claims", "RowVer", false)]
    [InlineData("ClaimReserveComponents", "RowVer", false)]
    [InlineData("Claims", "UserCreated", false)]
    [InlineData("ClaimDocuments", "UploadedByUserId", false)]
    [InlineData("ClaimDocuments", "StorageProvider", false)]
    [InlineData("ClaimAuditLogs", "CorrelationId", false)]
    [InlineData("ReserveHistory", "PreviousBalance", true)]
    [InlineData("ReserveHistory", "NewBalance", true)]
    [InlineData("ReserveHistory", "ApprovedAt", true)]
    [InlineData("ReserveHistory", "RejectedByUserId", true)]
    [InlineData("ClaimParties", "Email", true)]
    [InlineData("ClaimRiskObjects", "AssetReference", true)]
    [InlineData("Claims", "DeletedAt", true)]
    [InlineData("Claims", "AssignedHandlerName", true)]
    [InlineData("IdempotencyRecords", "RequestHash", false)]
    public async Task Column_nullability_matches_the_confirmed_design(string table, string column, bool nullable) =>
        Assert.Equal(nullable ? 1 : 0, await db.ScalarAsync<int>(
            $"SELECT CAST(is_nullable AS int) FROM sys.columns WHERE object_id = OBJECT_ID('{table}') AND name = '{column}'"));

    [Theory]
    [InlineData("UpdatedAt")]
    [InlineData("UserModified")]
    [InlineData("IsDeleted")]
    public async Task Audit_log_has_no_update_or_soft_delete_columns(string column) =>
        Assert.Equal(0, await db.ScalarAsync<int>(
            $"SELECT COUNT(*) FROM sys.columns WHERE object_id = OBJECT_ID('ClaimAuditLogs') AND name = '{column}'"));

    [Fact]
    public async Task Audit_log_has_an_append_only_trigger() =>
        Assert.Equal(1, await db.ScalarAsync<int>("SELECT COUNT(*) FROM sys.triggers WHERE name = 'TR_ClaimAuditLogs_AppendOnly'"));

    [Fact]
    public async Task Monetary_columns_use_decimal_19_4() =>
        Assert.Equal(0, await db.ScalarAsync<int>("""
            SELECT COUNT(*) FROM sys.columns c JOIN sys.types t ON c.user_type_id = t.user_type_id
            WHERE c.name IN ('CurrentAmount', 'Amount', 'PreviousBalance', 'NewBalance', 'EstimatedLossAmount')
              AND NOT (t.name = 'decimal' AND c.precision = 19 AND c.scale = 4)
            """));

    [Fact]
    public async Task Seed_data_is_present()
    {
        Assert.Equal(10, await db.ScalarAsync<int>("SELECT COUNT(*) FROM CauseOfLossCodes WHERE IsActive = 1"));
        Assert.Equal(5, await db.ScalarAsync<int>(
            $"SELECT COUNT(*) FROM Policies WHERE OrganisationId = '{DatabaseFixture.SeededOrganisationId}'"));
        Assert.Equal("Expired", await db.ScalarAsync<string>("SELECT Status FROM Policies WHERE PolicyNumber = 'POL-2023-000099'"));
    }
}

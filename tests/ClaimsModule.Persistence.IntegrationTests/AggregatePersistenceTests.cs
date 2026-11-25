using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Shared;
using ClaimsModule.Persistence.IntegrationTests.Infrastructure;
using ClaimsModule.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Persistence.IntegrationTests;

[Collection(DatabaseCollection.Name)]
public class AggregatePersistenceTests(DatabaseFixture db)
{
    private static readonly Guid Organisation = DatabaseFixture.SeededOrganisationId;
    private readonly TestUser _user = TestUser.For(Organisation);

    [Fact]
    public async Task Reserve_component_round_trips_with_its_history()
    {
        var claim = await SavedClaimAsync();
        var component = TestData.ReserveComponent(claim);
        var effective = TestData.AddTransaction(component, 1, 10_000m, ApprovalStatus.AutoApproved);
        var pending = TestData.AddTransaction(component, 2, -2_500.5m, ApprovalStatus.PendingApproval);

        await using (var context = db.CreateContext(_user))
        {
            new ReserveComponentRepository(context).Add(component);
            await context.SaveChangesAsync();
        }

        await using var read = db.CreateContext(_user);
        var repository = new ReserveComponentRepository(read);
        var byClaim = Assert.Single(await repository.ListByClaimAsync(claim.Id));
        var byTransaction = await repository.GetByTransactionIdAsync(pending.Id);

        Assert.Equal(component.Id, byTransaction!.Id);
        Assert.Equal(2, byClaim.Transactions.Count);
        var loadedPending = byClaim.Transactions.Single(t => t.Id == pending.Id);
        Assert.Equal(new Money(-2_500.5m), loadedPending.Amount);
        Assert.Null(loadedPending.PreviousBalance);
        Assert.Equal(AuthorityLevel.Supervisor, loadedPending.RequiredAuthority);
        Assert.Equal(effective.IdempotencyKey, byClaim.Transactions.Single(t => t.Id == effective.Id).IdempotencyKey);
    }

    [Fact]
    public async Task One_component_per_type_per_claim()
    {
        var claim = await SavedClaimAsync();
        await using var context = db.CreateContext(_user);
        context.ReserveComponents.Add(TestData.ReserveComponent(claim));
        context.ReserveComponents.Add(TestData.ReserveComponent(claim));

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [Fact]
    public async Task Idempotency_keys_are_unique()
    {
        var claim = await SavedClaimAsync();
        var first = TestData.ReserveComponent(claim, ReserveComponentType.Expense);
        var second = TestData.ReserveComponent(claim, ReserveComponentType.ALAE);
        var transaction = TestData.AddTransaction(first, 1, 100m, ApprovalStatus.AutoApproved);
        TestData.Set(TestData.AddTransaction(second, 1, 100m, ApprovalStatus.AutoApproved), nameof(ReserveTransaction.IdempotencyKey), transaction.IdempotencyKey);

        await using var context = db.CreateContext(_user);
        context.ReserveComponents.AddRange(first, second);

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [Fact]
    public async Task Removing_a_document_soft_deletes_it()
    {
        var claim = await SavedClaimAsync();
        var document = TestData.Document(claim);
        await using (var context = db.CreateContext(_user))
        {
            new ClaimDocumentRepository(context).Add(document);
            await context.SaveChangesAsync();
        }

        await using (var context = db.CreateContext(_user))
        {
            var loaded = await new ClaimDocumentRepository(context).GetByIdAsync(document.Id);
            context.ClaimDocuments.Remove(loaded!);
            await context.SaveChangesAsync();
        }

        await using var read = db.CreateContext(_user);
        Assert.Null(await new ClaimDocumentRepository(read).GetByIdAsync(document.Id));
        Assert.Equal(1, await db.ScalarAsync<int>(
            $"SELECT COUNT(*) FROM ClaimDocuments WHERE ClaimDocumentId = '{document.Id}' AND IsDeleted = 1 AND DeletedAt IS NOT NULL"));
    }

    [Fact]
    public async Task Document_size_must_be_positive()
    {
        var claim = await SavedClaimAsync();
        await using var context = db.CreateContext(_user);
        context.ClaimDocuments.Add(TestData.Document(claim, sizeBytes: 0));

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [Fact]
    public async Task Seeded_policies_are_tenant_scoped_and_cause_codes_are_global()
    {
        await using var own = db.CreateContext(_user);
        await using var other = db.CreateContext(TestUser.For(Guid.NewGuid()));

        var policy = await new PolicyRepository(own).GetByIdAsync(TestData.SeededPolicy.PolicyId);
        Assert.Equal(new DateOnly(2024, 1, 1), policy!.Period.EffectiveDate);
        Assert.Equal(["Vehicle", "Cargo"], policy.CoverageTypes);
        Assert.Null(await new PolicyRepository(other).GetByIdAsync(TestData.SeededPolicy.PolicyId));

        var cause = await new CauseOfLossCodeRepository(other).GetByCodeAsync(" col-fire ");
        Assert.Equal("Fire", cause!.Name);
    }

    private async Task<Domain.Claims.Claim> SavedClaimAsync()
    {
        var claim = TestData.Claim(Organisation);
        await using var context = db.CreateContext(_user);
        new ClaimRepository(context).Add(claim);
        await context.SaveChangesAsync();
        return claim;
    }
}

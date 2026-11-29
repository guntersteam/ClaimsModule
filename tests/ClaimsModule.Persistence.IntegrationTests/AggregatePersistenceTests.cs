using ClaimsModule.Domain.Claims;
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
        var effective = TestData.Submit(claim, [], ReserveComponentType.Indemnity, 10_000m);
        var pending = TestData.Submit(claim, [effective.Component], ReserveComponentType.Indemnity, 50_000m);

        await using (var context = db.CreateContext(_user))
        {
            new ReserveComponentRepository(context).Add(effective.Component);
            await context.SaveChangesAsync();
        }

        await using var read = db.CreateContext(_user);
        var repository = new ReserveComponentRepository(read);
        var byClaim = Assert.Single(await repository.ListByClaimAsync(claim.Id));
        var byTransaction = await repository.GetByTransactionIdAsync(pending.Transaction.Id);

        Assert.Equal(effective.Component.Id, byTransaction!.Id);
        Assert.Equal(new Money(10_000m), byClaim.CurrentAmount);
        var loadedPending = byClaim.Transactions.Single(t => t.Id == pending.Transaction.Id);
        Assert.Equal((new Money(50_000m), ApprovalStatus.PendingApproval, AuthorityLevel.Supervisor), (loadedPending.Amount, loadedPending.ApprovalStatus, loadedPending.RequiredAuthority));
        Assert.Null(loadedPending.PreviousBalance);
        Assert.Equal(effective.Transaction.IdempotencyKey, byClaim.Transactions.Single(t => t.Id == effective.Transaction.Id).IdempotencyKey);
    }

    [Fact]
    public async Task One_component_per_type_per_claim()
    {
        var claim = await SavedClaimAsync();
        await using var context = db.CreateContext(_user);
        context.ReserveComponents.Add(ReserveComponent.Open(claim.Id, Organisation, ReserveComponentType.Indemnity));
        context.ReserveComponents.Add(ReserveComponent.Open(claim.Id, Organisation, ReserveComponentType.Indemnity));

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [Fact]
    public async Task Idempotency_keys_are_unique()
    {
        var claim = await SavedClaimAsync();
        var first = TestData.Submit(claim, [], ReserveComponentType.Expense, 100m);
        var second = TestData.Submit(claim, [first.Component], ReserveComponentType.ALAE, 100m);
        DomainBypass.Set(second.Transaction, nameof(ReserveTransaction.IdempotencyKey), first.Transaction.IdempotencyKey);

        await using var context = db.CreateContext(_user);
        context.ReserveComponents.AddRange(first.Component, second.Component);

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
        var document = TestData.Document(claim);
        DomainBypass.Set(document, nameof(Domain.Documents.ClaimDocument.FileSizeBytes), 0L);
        await using var context = db.CreateContext(_user);
        context.ClaimDocuments.Add(document);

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

    private async Task<Claim> SavedClaimAsync()
    {
        var claim = TestData.Claim(Organisation, policy: TestData.SeededPolicy);
        await using var context = db.CreateContext(_user);
        new ClaimRepository(context).Add(claim);
        await context.SaveChangesAsync();
        return claim;
    }
}

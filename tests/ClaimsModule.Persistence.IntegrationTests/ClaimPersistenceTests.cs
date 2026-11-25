using ClaimsModule.Application.Common;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Claims.Events;
using ClaimsModule.Domain.Shared;
using ClaimsModule.Persistence.IntegrationTests.Infrastructure;
using ClaimsModule.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Persistence.IntegrationTests;

[Collection(DatabaseCollection.Name)]
public class ClaimPersistenceTests(DatabaseFixture db)
{
    private static readonly Guid Organisation = DatabaseFixture.SeededOrganisationId;

    [Fact]
    public async Task Claim_aggregate_round_trips_with_children_and_value_objects()
    {
        var user = TestUser.For(Organisation);
        var claim = TestData.Claim(Organisation, policy: TestData.SeededPolicy);
        await SaveAsync(user, claim);

        await using var context = db.CreateContext(user);
        var loaded = await new ClaimRepository(context).GetByIdAsync(claim.Id);

        Assert.NotNull(loaded);
        Assert.Equal(claim.Number, loaded.Number);
        Assert.Equal(TestData.SeededPolicy, loaded.Policy);
        Assert.Equal(new Money(25_000.1234m), loaded.LossEvent.EstimatedLossAmount);
        Assert.Equal("COL-FIRE", loaded.LossEvent.CauseOfLossCode);
        var party = Assert.Single(loaded.Parties);
        Assert.Equal(new PartyName(PartyType.Person, "Jane", "Doe", null), party.Name);
        Assert.Equal(new ContactDetails("jane@example.com", null), party.Contact);
        Assert.True(Assert.Single(loaded.RiskObjects).IsPrimary);
        Assert.Equal("BR-C-06", Assert.Single(loaded.ValidationIssues).RuleCode);

        var entry = context.Entry(loaded);
        Assert.Equal(user.UserId, entry.Property<Guid>("UserCreated").CurrentValue);
        Assert.NotEqual(default, entry.Property<DateTimeOffset>("CreatedAt").CurrentValue);
    }

    [Fact]
    public async Task Claim_without_policy_and_empty_contact_round_trips()
    {
        var user = TestUser.For(Organisation);
        var claim = TestData.Claim(Organisation);
        TestData.AddParty(claim, PartyRole.Witness, new PartyName(PartyType.Company, null, null, "Acme"), new ContactDetails(null, null));
        await SaveAsync(user, claim);

        await using var context = db.CreateContext(user);
        var loaded = await new ClaimRepository(context).GetByIdAsync(claim.Id);

        Assert.Null(loaded!.Policy);
        Assert.Contains(loaded.Parties, p => p.Contact == new ContactDetails(null, null));
    }

    [Fact]
    public async Task Claims_of_another_organisation_are_invisible()
    {
        var claim = TestData.Claim(Guid.NewGuid());
        await SaveAsync(TestUser.For(claim.OrganisationId), claim);

        await using var otherTenant = db.CreateContext(TestUser.For(Organisation));
        await using var noTenant = db.CreateContext(TestUser.For(null));

        Assert.Null(await new ClaimRepository(otherTenant).GetByIdAsync(claim.Id));
        Assert.Null(await new ClaimRepository(noTenant).GetByIdAsync(claim.Id));
        Assert.False(await noTenant.Claims.AnyAsync());
    }

    [Fact]
    public async Task Writes_without_or_outside_the_callers_organisation_are_rejected()
    {
        await using (var noTenant = db.CreateContext(TestUser.For(null)))
        {
            noTenant.Claims.Add(TestData.Claim(Organisation));
            await Assert.ThrowsAsync<ForbiddenAccessException>(() => noTenant.SaveChangesAsync());
        }

        await using var otherTenant = db.CreateContext(TestUser.For(Guid.NewGuid()));
        otherTenant.Claims.Add(TestData.Claim(Organisation));
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => otherTenant.SaveChangesAsync());
    }

    [Fact]
    public async Task Concurrent_updates_of_the_same_claim_conflict()
    {
        var user = TestUser.For(Organisation);
        var claim = TestData.Claim(Organisation);
        await SaveAsync(user, claim);

        await using var first = db.CreateContext(user);
        await using var second = db.CreateContext(user);
        var a = await first.Claims.SingleAsync(c => c.Id == claim.Id);
        var b = await second.Claims.SingleAsync(c => c.Id == claim.Id);

        TestData.Set(a, nameof(Claim.Notes), "first");
        await first.SaveChangesAsync();
        TestData.Set(b, nameof(Claim.Notes), "second");

        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => second.SaveChangesAsync());
        Assert.NotNull(first.Entry(a).Property<DateTimeOffset?>("UpdatedAt").CurrentValue);
    }

    [Fact]
    public async Task Claim_number_is_unique_per_organisation_only()
    {
        var number = ClaimNumber.Create(2026, 9_000_001).Value;
        await SaveAsync(TestUser.For(Organisation), TestData.Claim(Organisation, number));

        var otherOrganisation = Guid.NewGuid();
        await SaveAsync(TestUser.For(otherOrganisation), TestData.Claim(otherOrganisation, number));

        await Assert.ThrowsAsync<DbUpdateException>(() => SaveAsync(TestUser.For(Organisation), TestData.Claim(Organisation, number)));
    }

    [Fact]
    public async Task Loss_event_must_reference_an_existing_cause_of_loss_code() =>
        await Assert.ThrowsAsync<DbUpdateException>(() =>
            SaveAsync(TestUser.For(Organisation), TestData.Claim(Organisation, causeOfLossCode: "COL-UNKNOWN")));

    [Fact]
    public async Task Only_one_primary_risk_object_per_claim()
    {
        var claim = TestData.Claim(Organisation);
        TestData.AddRiskObject(claim, isPrimary: true);

        await Assert.ThrowsAsync<DbUpdateException>(() => SaveAsync(TestUser.For(Organisation), claim));
    }

    [Fact]
    public async Task Domain_events_are_dispatched_before_commit_and_published_after_commit()
    {
        var user = TestUser.For(Organisation);
        var dispatcher = new RecordingDispatcher();
        await using var context = db.CreateContext(user, dispatcher);
        var claim = TestData.Claim(Organisation);
        var created = new ClaimCreated(claim.Id, Organisation, user.UserId, TestData.Now, claim.Number.Value, null, "COL-FIRE", TestData.Now, 1, 1);
        TestData.RaiseEvent(claim, created);

        await context.ExecuteInTransactionAsync(async ct =>
        {
            context.Claims.Add(claim);
            await context.SaveChangesAsync(ct);
            Assert.Equal([created], dispatcher.BeforeCommit);
            Assert.Empty(dispatcher.AfterCommit);
            return true;
        });

        Assert.Equal([created], dispatcher.AfterCommit);
        Assert.Empty(claim.DomainEvents);
    }

    private async Task SaveAsync(TestUser user, Claim claim)
    {
        await using var context = db.CreateContext(user);
        new ClaimRepository(context).Add(claim);
        await context.SaveChangesAsync();
    }
}

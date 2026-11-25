using System.Reflection;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Documents;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Shared;

namespace ClaimsModule.Persistence.IntegrationTests.Infrastructure;

// TEMPORARY (decision Q12): the domain is still a skeleton without factory methods, so test aggregates are assembled
// by setting private state through reflection. Replace these builders with the domain factory methods once they exist.
internal static class TestData
{
    public static readonly DateTimeOffset Now = new(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);

    private static int _claimSequence;

    public static PolicyReference SeededPolicy { get; } =
        new(Guid.Parse("8d2f6b1a-0c4e-4f3a-9b1d-000000001001"), "POL-2024-001001", "Meridian Transport LLC");

    public static Claim Claim(Guid organisationId, string? claimNumber = null, string causeOfLossCode = "COL-FIRE", PolicyReference? policy = null)
    {
        var claim = New<Domain.Claims.Claim>();
        Set(claim, nameof(Domain.Claims.Claim.OrganisationId), organisationId);
        Set(claim, nameof(Domain.Claims.Claim.Number), new ClaimNumber(claimNumber ?? NextClaimNumber()));
        Set(claim, nameof(Domain.Claims.Claim.Status), ClaimStatus.Draft);
        Set(claim, nameof(Domain.Claims.Claim.Policy), policy);
        Set(claim, nameof(Domain.Claims.Claim.ReportedDate), Now);

        var loss = New<LossEvent>();
        Set(loss, nameof(LossEvent.ClaimId), claim.Id);
        Set(loss, nameof(LossEvent.OrganisationId), organisationId);
        Set(loss, nameof(LossEvent.LossDate), Now.AddDays(-2));
        Set(loss, nameof(LossEvent.LossDescription), "Fire in the warehouse destroyed stored goods.");
        Set(loss, nameof(LossEvent.LossLocation), "Main street 1");
        Set(loss, nameof(LossEvent.CauseOfLossCode), causeOfLossCode);
        Set(loss, nameof(LossEvent.EstimatedLossAmount), new Money(25_000.1234m));
        Set(loss, nameof(LossEvent.ReportDate), Now);
        Set(loss, nameof(LossEvent.PoliceReportNumber), "PR-1");
        Set(claim, nameof(Domain.Claims.Claim.LossEvent), loss);

        AddParty(claim, PartyRole.Claimant, new PartyName(PartyType.Person, "Jane", "Doe", null), new ContactDetails("jane@example.com", null));
        AddRiskObject(claim, isPrimary: true);
        AddTo(claim, "_validationIssues", new ValidationIssue("BR-C-06", ValidationSeverity.Warning, "PolicyId", "No policy linked."));
        return claim;
    }

    public static ClaimParty AddParty(Claim claim, PartyRole role, PartyName name, ContactDetails contact)
    {
        var party = New<ClaimParty>();
        Set(party, nameof(ClaimParty.ClaimId), claim.Id);
        Set(party, nameof(ClaimParty.OrganisationId), claim.OrganisationId);
        Set(party, nameof(ClaimParty.Role), role);
        Set(party, nameof(ClaimParty.Name), name);
        Set(party, nameof(ClaimParty.Contact), contact);
        Set(party, nameof(ClaimParty.IsActive), true);
        AddTo(claim, "_parties", party);
        return party;
    }

    public static ClaimRiskObject AddRiskObject(Claim claim, bool isPrimary)
    {
        var riskObject = New<ClaimRiskObject>();
        Set(riskObject, nameof(ClaimRiskObject.ClaimId), claim.Id);
        Set(riskObject, nameof(ClaimRiskObject.OrganisationId), claim.OrganisationId);
        Set(riskObject, nameof(ClaimRiskObject.AssetType), AssetType.Equipment);
        Set(riskObject, nameof(ClaimRiskObject.AssetDescription), "Forklift");
        Set(riskObject, nameof(ClaimRiskObject.IsPrimary), isPrimary);
        AddTo(claim, "_riskObjects", riskObject);
        return riskObject;
    }

    public static ReserveComponent ReserveComponent(Claim claim, ReserveComponentType type = ReserveComponentType.Indemnity)
    {
        var component = New<ReserveComponent>();
        Set(component, nameof(Domain.Reserves.ReserveComponent.ClaimId), claim.Id);
        Set(component, nameof(Domain.Reserves.ReserveComponent.OrganisationId), claim.OrganisationId);
        Set(component, nameof(Domain.Reserves.ReserveComponent.Component), type);
        Set(component, nameof(Domain.Reserves.ReserveComponent.CurrentAmount), new Money(0m));
        Set(component, nameof(Domain.Reserves.ReserveComponent.Status), ReserveComponentStatus.Active);
        return component;
    }

    public static ReserveTransaction AddTransaction(ReserveComponent component, int sequence, decimal delta, ApprovalStatus status)
    {
        var transaction = New<ReserveTransaction>();
        Set(transaction, nameof(ReserveTransaction.ReserveComponentId), component.Id);
        Set(transaction, nameof(ReserveTransaction.ClaimId), component.ClaimId);
        Set(transaction, nameof(ReserveTransaction.OrganisationId), component.OrganisationId);
        Set(transaction, nameof(ReserveTransaction.ChangeSequence), sequence);
        Set(transaction, nameof(ReserveTransaction.TransactionType), ReserveTransactionType.Add);
        Set(transaction, nameof(ReserveTransaction.Amount), new Money(delta));
        Set(transaction, nameof(ReserveTransaction.RequiredAuthority), AuthorityLevel.Supervisor);
        Set(transaction, nameof(ReserveTransaction.ApprovalStatus), status);
        Set(transaction, nameof(ReserveTransaction.ChangeReason), "Initial reserve");
        Set(transaction, nameof(ReserveTransaction.PostingStatus), PostingStatus.Pending);
        Set(transaction, nameof(ReserveTransaction.IdempotencyKey), new GlIdempotencyKey($"Reserve:{component.Id}:Change:{sequence}"));
        Set(transaction, nameof(ReserveTransaction.SubmittedByUserId), Guid.NewGuid());
        AddTo(component, "_transactions", transaction);
        return transaction;
    }

    public static ClaimDocument Document(Claim claim, long sizeBytes = 1024)
    {
        var document = New<ClaimDocument>();
        Set(document, nameof(ClaimDocument.ClaimId), claim.Id);
        Set(document, nameof(ClaimDocument.OrganisationId), claim.OrganisationId);
        Set(document, nameof(ClaimDocument.DocumentType), DocumentType.PoliceReport);
        Set(document, nameof(ClaimDocument.DocumentName), "report.pdf");
        Set(document, nameof(ClaimDocument.BlobPath), $"{claim.OrganisationId}/{claim.Id}/{document.Id}/report.pdf");
        Set(document, nameof(ClaimDocument.ContentType), "application/pdf");
        Set(document, nameof(ClaimDocument.FileSizeBytes), sizeBytes);
        Set(document, nameof(ClaimDocument.UploadedAt), Now);
        Set(document, nameof(ClaimDocument.UploadedByUserId), Guid.NewGuid());
        return document;
    }

    public static void Set(object target, string propertyName, object? value)
    {
        var property = FindProperty(target.GetType(), propertyName);
        if (property.SetMethod is not null)
        {
            property.SetValue(target, value);
            return;
        }

        var field = property.DeclaringType!.GetField($"<{propertyName}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException($"No setter or backing field for {target.GetType().Name}.{propertyName}.");
        field.SetValue(target, value);
    }

    public static void RaiseEvent(AggregateRoot aggregate, IDomainEvent domainEvent) =>
        typeof(AggregateRoot)
            .GetMethod("Raise", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(aggregate, [domainEvent]);

    private static string NextClaimNumber() =>
        ClaimNumber.Create(2026, Interlocked.Increment(ref _claimSequence) + (Environment.ProcessId % 1000 * 1000)).Value;

    private static T New<T>()
        where T : Entity
    {
        var instance = (T)Activator.CreateInstance(typeof(T), nonPublic: true)!;
        typeof(Entity).GetProperty(nameof(Entity.Id))!.SetValue(instance, SequentialGuid.NewGuid());
        return instance;
    }

    private static void AddTo<TItem>(object target, string fieldName, TItem item)
    {
        var field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException($"No field {fieldName} on {target.GetType().Name}.");
        ((List<TItem>)field.GetValue(target)!).Add(item);
    }

    private static PropertyInfo FindProperty(Type type, string name)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            var property = current.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            if (property is not null)
            {
                return property;
            }
        }

        throw new InvalidOperationException($"Property {type.Name}.{name} not found.");
    }
}

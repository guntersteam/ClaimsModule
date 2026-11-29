namespace ClaimsModule.API.ExecutionContext;

public sealed class TenancyOptions
{
    public const string SectionName = "Tenancy";

    // Honoured only in the Development environment (decision Q11).
    public Guid? DefaultOrganisationId { get; init; }
}

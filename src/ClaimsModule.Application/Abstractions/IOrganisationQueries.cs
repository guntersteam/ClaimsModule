namespace ClaimsModule.Application.Abstractions;

public interface IOrganisationQueries
{
    Task<IReadOnlyList<Guid>> ListOrganisationIdsAsync(CancellationToken cancellationToken = default);
}

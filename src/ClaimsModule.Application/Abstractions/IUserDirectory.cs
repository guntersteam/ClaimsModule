namespace ClaimsModule.Application.Abstractions;

public interface IUserDirectory
{
    Task<DirectoryUser?> FindAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DirectoryUser>> ListAsync(Guid organisationId, CancellationToken cancellationToken = default);
}

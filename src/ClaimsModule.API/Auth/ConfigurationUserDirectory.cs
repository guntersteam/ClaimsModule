using ClaimsModule.Application.Abstractions;
using Microsoft.Extensions.Options;

namespace ClaimsModule.API.Auth;

public sealed class ConfigurationUserDirectory(IOptions<MockAuthOptions> options) : IUserDirectory
{
    public Task<DirectoryUser?> FindAsync(Guid userId, CancellationToken cancellationToken = default) =>
        Task.FromResult(options.Value.MockUsers.Where(u => u.UserId == userId).Select(ToDirectoryUser).FirstOrDefault());

    public Task<IReadOnlyList<DirectoryUser>> ListAsync(Guid organisationId, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<DirectoryUser> users = options.Value.MockUsers.Where(u => u.OrganisationId == organisationId).Select(ToDirectoryUser).ToList();
        return Task.FromResult(users);
    }

    private static DirectoryUser ToDirectoryUser(MockUserOptions user) => new(user.UserId, user.DisplayName, user.Role, user.OrganisationId);
}

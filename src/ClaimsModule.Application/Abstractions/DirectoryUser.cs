using ClaimsModule.Domain.Shared;

namespace ClaimsModule.Application.Abstractions;

public sealed record DirectoryUser(Guid UserId, string DisplayName, UserRole Role, Guid OrganisationId);

using ClaimsModule.Domain.Shared;

namespace ClaimsModule.API.Contracts.Auth;

public sealed record MockUserDto(string Username, Guid UserId, string DisplayName, UserRole Role, Guid OrganisationId);

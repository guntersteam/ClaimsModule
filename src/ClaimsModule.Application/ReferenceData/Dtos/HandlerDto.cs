using ClaimsModule.Domain.Shared;

namespace ClaimsModule.Application.ReferenceData.Dtos;

public sealed record HandlerDto(Guid UserId, string DisplayName, UserRole Role);

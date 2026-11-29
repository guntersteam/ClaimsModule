using ClaimsModule.Domain.Reserves;

namespace ClaimsModule.Application.Claims.Commands.CreateClaim;

public sealed record InitialReserveDto(ReserveComponentType Component, decimal Amount, string? ChangeReason);

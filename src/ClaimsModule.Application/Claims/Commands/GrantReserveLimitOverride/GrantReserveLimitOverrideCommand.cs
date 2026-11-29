using ClaimsModule.Application.Abstractions.Messaging;
using MediatR;

namespace ClaimsModule.Application.Claims.Commands.GrantReserveLimitOverride;

public sealed record GrantReserveLimitOverrideCommand(Guid ClaimId) : ICommand<Unit>;

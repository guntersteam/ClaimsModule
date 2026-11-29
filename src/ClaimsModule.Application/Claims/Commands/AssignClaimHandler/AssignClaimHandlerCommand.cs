using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Claims.Dtos;

namespace ClaimsModule.Application.Claims.Commands.AssignClaimHandler;

public sealed record AssignClaimHandlerCommand(Guid ClaimId, Guid HandlerId) : ICommand<ClaimStatusResult>;

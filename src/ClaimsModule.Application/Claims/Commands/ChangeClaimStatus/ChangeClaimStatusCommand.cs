using ClaimsModule.Application.Abstractions.Messaging;
using ClaimsModule.Application.Claims.Dtos;
using ClaimsModule.Domain.Claims;

namespace ClaimsModule.Application.Claims.Commands.ChangeClaimStatus;

public sealed record ChangeClaimStatusCommand(Guid ClaimId, ClaimStatus TargetStatus, string? Reason, bool AcknowledgeOpenReserves)
    : ICommand<ClaimStatusResult>;

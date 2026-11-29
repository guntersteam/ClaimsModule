using ClaimsModule.Application.Abstractions.Messaging;
using MediatR;

namespace ClaimsModule.Application.Claims.Commands.UpdateClaimNotes;

public sealed record UpdateClaimNotesCommand(Guid ClaimId, string? Notes) : ICommand<Unit>;

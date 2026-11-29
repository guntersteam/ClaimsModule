using ClaimsModule.Application.Abstractions.Messaging;

namespace ClaimsModule.Application.BackgroundProcessing.Commands.MarkReservePostingFailed;

public sealed record MarkReservePostingFailedCommand(Guid ReserveTransactionId, Guid ClaimId, string IdempotencyKey, string? JobId, string FailureReason)
    : ICommand<bool>;

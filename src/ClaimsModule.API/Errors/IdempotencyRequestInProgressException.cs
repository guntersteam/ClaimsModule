namespace ClaimsModule.API.Errors;

public sealed class IdempotencyRequestInProgressException()
    : Exception("A request with the same Idempotency-Key is still being processed.");

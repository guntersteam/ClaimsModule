namespace ClaimsModule.Domain.Shared;

/// <summary>Monetary amount with DECIMAL(19,4) precision. The currency is implicitly USD (assumption A-02).</summary>
public readonly record struct Money(decimal Amount);

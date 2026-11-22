using ClaimsModule.Domain.Shared;

namespace ClaimsModule.Domain.Reserves;

/// <summary>
/// Claim-wide snapshot of all reserve components, consumed by the Claim's transition guards (PendingPayment, Close,
/// Withdraw) so the Claim aggregate never loads reserve aggregates itself.
/// </summary>
public sealed record ReservePosition(bool HasPendingApproval, bool HasApprovedTransaction, bool HasNonZeroBalance, Money NetTotal);

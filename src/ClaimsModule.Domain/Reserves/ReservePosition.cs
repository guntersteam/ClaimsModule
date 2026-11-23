using ClaimsModule.Domain.Shared;

namespace ClaimsModule.Domain.Reserves;

public sealed record ReservePosition(bool HasPendingApproval, bool HasApprovedTransaction, bool HasNonZeroBalance, Money NetTotal);

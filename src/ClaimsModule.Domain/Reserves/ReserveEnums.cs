namespace ClaimsModule.Domain.Reserves;

/// <summary>Reserve component types (§6.2).</summary>
public enum ReserveComponentType
{
    Indemnity,
    Expense,
    ALAE,

    /// <summary>Expected recovery. Uses the inverse sign: its balance is always ≤ 0.</summary>
    SubrogationRecoverable,
}

public enum ReserveComponentStatus
{
    Active,
    Closed,
}

/// <summary>Transaction semantics (decision Q-09). The request amount is always positive; SubrogationRecoverable mirrors the sign.</summary>
public enum ReserveTransactionType
{
    /// <summary>Balance += amount. Also opens a new component.</summary>
    Add,

    /// <summary>Amount is the new target balance; delta = target − current balance.</summary>
    Adjust,

    /// <summary>No amount; delta = −current balance (zeroes the component).</summary>
    Reverse,
}

public enum ApprovalStatus
{
    AutoApproved,
    PendingApproval,
    Approved,
    Rejected,
    Cancelled,
}

public enum PostingStatus
{
    Pending,
    Posted,
    Failed,
    Cancelled,
}

/// <summary>Approval tier required for a reserve transaction (§6.3).</summary>
public enum AuthorityLevel
{
    Auto,
    Supervisor,
    Manager,
}

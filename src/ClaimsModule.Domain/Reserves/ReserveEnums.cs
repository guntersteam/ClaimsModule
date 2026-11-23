namespace ClaimsModule.Domain.Reserves;

public enum ReserveComponentType
{
    Indemnity,
    Expense,
    ALAE,
    SubrogationRecoverable,
}

public enum ReserveComponentStatus
{
    Active,
    Closed,
}

public enum ReserveTransactionType
{
    Add,
    Adjust,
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

public enum AuthorityLevel
{
    Auto,
    Supervisor,
    Manager,
}

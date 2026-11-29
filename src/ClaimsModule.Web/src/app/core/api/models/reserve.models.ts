export type ReserveComponentType = 'Indemnity' | 'Expense' | 'ALAE' | 'SubrogationRecoverable';
export const RESERVE_COMPONENTS: readonly ReserveComponentType[] = ['Indemnity', 'Expense', 'ALAE', 'SubrogationRecoverable'];
export type ReserveComponentStatus = 'Active' | 'Closed';
export type ReserveTransactionType = 'Add' | 'Adjust' | 'Reverse';
export const RESERVE_TRANSACTION_TYPES: readonly ReserveTransactionType[] = ['Add', 'Adjust', 'Reverse'];
export type ApprovalStatus = 'AutoApproved' | 'PendingApproval' | 'Approved' | 'Rejected' | 'Cancelled';
export type PostingStatus = 'Pending' | 'Posted' | 'Failed' | 'Cancelled';
export type AuthorityLevel = 'Auto' | 'Supervisor' | 'Manager';

export interface ReserveComponentSummary {
  reserveComponentId: string;
  component: ReserveComponentType;
  status: ReserveComponentStatus;
  currentBalance: number;
  pendingAmount: number;
}

export interface ReserveTransaction {
  reserveTransactionId: string;
  reserveComponentId: string;
  component: ReserveComponentType;
  changeSequence: number;
  transactionType: ReserveTransactionType;
  amount: number;
  previousBalance: number | null;
  newBalance: number | null;
  requiredAuthority: AuthorityLevel;
  approvalStatus: ApprovalStatus;
  changeReason: string;
  submittedByUserId: string;
  submittedAt: string;
  approvedByUserId: string | null;
  approvedAt: string | null;
  rejectedByUserId: string | null;
  rejectedAt: string | null;
  rejectionReason: string | null;
  postingStatus: PostingStatus;
  postingJobId: string | null;
}

export interface ClaimReserves {
  components: ReserveComponentSummary[];
  transactions: ReserveTransaction[];
  netTotal: number;
}

export interface RuleWarning {
  ruleCode: string;
  field: string;
  message: string;
}

export interface SubmitReserveRequest {
  component: ReserveComponentType;
  transactionType: ReserveTransactionType;
  amount: number | null;
  changeReason: string;
}

export interface ReserveTransactionResult {
  transaction: ReserveTransaction;
  warnings: RuleWarning[];
}

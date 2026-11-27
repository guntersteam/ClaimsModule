// Typed mirror of the Phase 3 API contract (BACKEND_IMPLEMENTATION.md §4). Enums are serialised as strings, dates as
// ISO-8601 strings, money as JSON numbers.

export type ClaimStatus = 'Draft' | 'Open' | 'UnderInvestigation' | 'PendingPayment' | 'Closed' | 'Reopened' | 'Withdrawn';
export const CLAIM_STATUSES: readonly ClaimStatus[] = [
  'Draft',
  'Open',
  'UnderInvestigation',
  'PendingPayment',
  'Closed',
  'Reopened',
  'Withdrawn',
];

export type ClaimSeverity = 'Catastrophic' | 'Critical' | 'Standard' | 'Minor';
export type PartyRole = 'Claimant' | 'Insured' | 'ThirdParty' | 'Witness' | 'Attorney';
export const PARTY_ROLES: readonly PartyRole[] = ['Claimant', 'Insured', 'ThirdParty', 'Witness', 'Attorney'];
export type PartyType = 'Person' | 'Company';
export const PARTY_TYPES: readonly PartyType[] = ['Person', 'Company'];
export type AssetType = 'Vehicle' | 'Property' | 'Person' | 'Equipment' | 'Other';
export const ASSET_TYPES: readonly AssetType[] = ['Vehicle', 'Property', 'Person', 'Equipment', 'Other'];
export type ValidationSeverity = 'Warning' | 'Critical';
export type DocumentType = 'PoliceReport' | 'MedicalReport' | 'Invoice' | 'Other';
export const DOCUMENT_TYPES: readonly DocumentType[] = ['PoliceReport', 'MedicalReport', 'Invoice', 'Other'];
export type PolicyStatus = 'Active' | 'Expired' | 'Cancelled';
export type PerilCategory = 'Property' | 'Auto' | 'Liability' | 'Weather' | 'Equipment' | 'Crime' | 'General';
export type ReserveComponentType = 'Indemnity' | 'Expense' | 'ALAE' | 'SubrogationRecoverable';
export const RESERVE_COMPONENTS: readonly ReserveComponentType[] = ['Indemnity', 'Expense', 'ALAE', 'SubrogationRecoverable'];
export type ReserveComponentStatus = 'Active' | 'Closed';
export type ReserveTransactionType = 'Add' | 'Adjust' | 'Reverse';
export const RESERVE_TRANSACTION_TYPES: readonly ReserveTransactionType[] = ['Add', 'Adjust', 'Reverse'];
export type ApprovalStatus = 'AutoApproved' | 'PendingApproval' | 'Approved' | 'Rejected' | 'Cancelled';
export type PostingStatus = 'Pending' | 'Posted' | 'Failed' | 'Cancelled';
export type AuthorityLevel = 'Auto' | 'Supervisor' | 'Manager';
export type UserRole = 'Handler' | 'Supervisor' | 'Manager';

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
}

// ---- Auth ----
export interface MockUser {
  username: string;
  userId: string;
  displayName: string;
  role: UserRole;
  organisationId: string;
}

export interface MockLoginResponse {
  accessToken: string;
  expiresAt: string;
  user: MockUser;
}

// ---- Reference data ----
export interface CauseOfLossCode {
  code: string;
  name: string;
  perilCategory: PerilCategory;
  sortOrder: number;
}

export interface ClaimStatusInfo {
  status: ClaimStatus;
  validNextStatuses: ClaimStatus[];
}

export interface Policy {
  policyId: string;
  policyNumber: string;
  clientName: string;
  effectiveDate: string; // yyyy-MM-dd
  expirationDate: string; // yyyy-MM-dd
  status: PolicyStatus;
  coverageTypes: string[];
}

export interface DirectoryUser {
  userId: string;
  displayName: string;
  role: UserRole;
}

export interface ReserveAuthorityThresholds {
  autoApprovalLimit: number;
  supervisorLimit: number;
  managerLimit: number;
  aggregateClaimLimit: number;
}

// ---- Claims ----
export interface ValidationIssue {
  issueId: string;
  ruleCode: string;
  severity: ValidationSeverity;
  field: string;
  message: string;
  isAcknowledged: boolean;
  acknowledgedAt: string | null;
  acknowledgedByUserId: string | null;
}

export interface ClaimSummary {
  claimId: string;
  claimNumber: string;
  policyNumber: string | null;
  clientName: string | null;
  lossDate: string;
  causeOfLossCode: string;
  causeOfLossName: string | null;
  status: ClaimStatus;
  assignedHandlerId: string | null;
  assignedHandlerName: string | null;
  reportedDate: string;
  totalReserves: number;
  isSlaBreached: boolean;
}

export interface LossEvent {
  lossDate: string;
  lossDescription: string;
  lossLocation: string | null;
  causeOfLossCode: string;
  causeOfLossName: string | null;
  estimatedLossAmount: number | null;
  reportDate: string;
  policeReportNumber: string | null;
}

export interface Party {
  partyId: string;
  role: PartyRole;
  partyType: PartyType;
  firstName: string | null;
  lastName: string | null;
  companyName: string | null;
  displayName: string;
  email: string | null;
  phone: string | null;
  notes: string | null;
  isActive: boolean;
}

export interface RiskObject {
  riskObjectId: string;
  assetType: AssetType;
  assetDescription: string;
  damageDescription: string | null;
  assetReference: string | null;
  isPrimary: boolean;
}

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

export interface ClaimDocument {
  documentId: string;
  documentType: DocumentType;
  documentName: string;
  contentType: string;
  fileSizeBytes: number;
  uploadedAt: string;
  uploadedByUserId: string;
  notes: string | null;
  downloadUrl: string | null;
}

export interface AuditEntry {
  auditLogId: string;
  eventType: string;
  description: string;
  oldValue: string | null;
  newValue: string | null;
  relatedEntityId: string | null;
  relatedEntityType: string | null;
  correlationId: string;
  createdAt: string;
  createdByUserId: string | null;
}

export interface ClaimDetail {
  claimId: string;
  claimNumber: string;
  status: ClaimStatus;
  validNextStatuses: ClaimStatus[];
  severity: ClaimSeverity | null;
  reportedDate: string;
  policyId: string | null;
  policyNumber: string | null;
  clientName: string | null;
  assignedHandlerId: string | null;
  assignedHandlerName: string | null;
  reserveLimitOverride: boolean;
  closedAt: string | null;
  closureReason: string | null;
  notes: string | null;
  isSlaBreached: boolean;
  lossEvent: LossEvent;
  parties: Party[];
  riskObjects: RiskObject[];
  validationIssues: ValidationIssue[];
  reserves: ReserveComponentSummary[];
  documents: ClaimDocument[];
  recentAuditEntries: AuditEntry[];
}

export interface ClaimListQuery {
  status?: ClaimStatus[];
  dateFrom?: string;
  dateTo?: string;
  assignedHandlerId?: string;
  causeOfLossCode?: string;
  policyId?: string;
  search?: string;
  page: number;
  pageSize: number;
}

export interface PartyInput {
  role: PartyRole;
  partyType: PartyType;
  firstName: string | null;
  lastName: string | null;
  companyName: string | null;
  email: string | null;
  phone: string | null;
  notes: string | null;
}

export interface RiskObjectInput {
  assetType: AssetType;
  assetDescription: string;
  damageDescription: string | null;
  assetReference: string | null;
  isPrimary: boolean;
}

export interface InitialReserveInput {
  component: ReserveComponentType;
  amount: number;
  changeReason: string | null;
}

export interface CreateClaimRequest {
  policyId: string | null;
  lossDate: string;
  lossDescription: string;
  lossLocation: string | null;
  causeOfLossCode: string;
  estimatedLossAmount: number | null;
  policeReportNumber: string | null;
  parties: PartyInput[];
  riskObjects: RiskObjectInput[];
  initialReserve: InitialReserveInput | null;
  notes: string | null;
}

export interface RuleWarning {
  ruleCode: string;
  field: string;
  message: string;
}

export interface CreateClaimResult {
  claimId: string;
  claimNumber: string;
  status: ClaimStatus;
  validationIssues: ValidationIssue[];
  reserveWarnings: RuleWarning[];
  initialReserve: ReserveTransaction | null;
}

export interface ChangeStatusRequest {
  targetStatus: ClaimStatus;
  reason: string | null;
  acknowledgeOpenReserves: boolean;
}

export interface ClaimStatusResult {
  claimId: string;
  status: ClaimStatus;
  validNextStatuses: ClaimStatus[];
  assignedHandlerId: string | null;
}

// ---- Reserves ----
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

// ---- Documents ----
export interface UploadDocumentRequest {
  file: File;
  documentType: DocumentType;
  notes: string | null;
}

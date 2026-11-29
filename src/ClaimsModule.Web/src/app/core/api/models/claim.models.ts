import { AuditEntry } from './audit.models';
import { ClaimDocument } from './document.models';
import { ReserveComponentSummary, ReserveComponentType, ReserveTransaction, RuleWarning } from './reserve.models';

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

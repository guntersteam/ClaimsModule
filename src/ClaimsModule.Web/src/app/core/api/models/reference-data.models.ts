import { ClaimStatus } from './claim.models';

export type PolicyStatus = 'Active' | 'Expired' | 'Cancelled';
export type PerilCategory = 'Property' | 'Auto' | 'Liability' | 'Weather' | 'Equipment' | 'Crime' | 'General';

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

export interface ReserveAuthorityThresholds {
  autoApprovalLimit: number;
  supervisorLimit: number;
  managerLimit: number;
  aggregateClaimLimit: number;
}

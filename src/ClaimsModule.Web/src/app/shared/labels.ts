import { ApprovalStatus, ClaimStatus, PostingStatus } from '../core/api/api.models';

/** 'UnderInvestigation' → 'Under investigation', 'ThirdParty' → 'Third party'; acronyms such as 'ALAE' stay as-is. */
export function humanize(value: string | null | undefined): string {
  if (!value) {
    return '';
  }
  if (value === value.toUpperCase()) {
    return value;
  }
  const words = value.replace(/([a-z0-9])([A-Z])/g, '$1 $2').split(' ');
  return words.map((word, index) => (index === 0 ? word : word.toLowerCase())).join(' ');
}

export type Tone = 'neutral' | 'info' | 'success' | 'warning' | 'danger';

export function approvalTone(status: ApprovalStatus): Tone {
  switch (status) {
    case 'AutoApproved':
    case 'Approved':
      return 'success';
    case 'PendingApproval':
      return 'warning';
    case 'Rejected':
      return 'danger';
    default:
      return 'neutral';
  }
}

export function postingTone(status: PostingStatus): Tone {
  switch (status) {
    case 'Posted':
      return 'success';
    case 'Pending':
      return 'info';
    case 'Failed':
      return 'danger';
    default:
      return 'neutral';
  }
}

/** Audit event badge tones: failures and breaches stand out, everything else is informational. */
export function auditTone(eventType: string): Tone {
  if (eventType.includes('FAILED') || eventType.includes('REJECTED') || eventType === 'SLA_BREACH_DETECTED') {
    return 'danger';
  }
  if (eventType.includes('APPROVED') || eventType === 'GL_POSTING_SIMULATED' || eventType === 'CLAIM_CLOSED') {
    return 'success';
  }
  if (eventType.startsWith('VALIDATION_ISSUE') || eventType === 'RESERVE_RETRACTED') {
    return 'warning';
  }
  return 'info';
}

export function claimStatusLabel(status: ClaimStatus): string {
  return humanize(status);
}

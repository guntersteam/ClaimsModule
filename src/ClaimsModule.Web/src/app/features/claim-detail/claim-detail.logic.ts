import {
  ClaimDetail,
  ClaimReserves,
  ClaimStatus,
  ReserveComponentType,
  ReserveTransactionType,
  ValidationIssue,
} from '../../core/api/api.models';

/** Display-only checks. The API re-validates everything and its 422 `ruleCodes` are always shown (decision F-4). */
export interface ChecklistItem {
  code: string;
  label: string;
  ok: boolean;
  /** Blocking items prevent confirming; the others only need an explicit confirmation. */
  blocking: boolean;
}

/** [S] §4.3 closure conditions CC-01..CC-04, derived from the loaded claim and reserves. */
export function closureChecklist(claim: ClaimDetail, reserves: ClaimReserves | null): ChecklistItem[] {
  const pending = (reserves?.transactions ?? []).some((t) => t.approvalStatus === 'PendingApproval');
  const critical = claim.validationIssues.some((i) => i.severity === 'Critical');
  const claimant = claim.parties.some((p) => p.isActive && p.role === 'Claimant');
  const openReserves = (reserves?.components ?? claim.reserves).some((c) => c.currentBalance > 0);
  return [
    { code: 'CC-01', label: 'No reserve transactions are waiting for approval', ok: !pending, blocking: true },
    { code: 'CC-02', label: 'No unresolved critical validation issues', ok: !critical, blocking: true },
    { code: 'CC-03', label: 'At least one active Claimant party', ok: claimant, blocking: true },
    {
      code: 'CC-04',
      label: openReserves ? 'Open reserve balances remain — confirm closure with a justification' : 'No open reserve balances',
      ok: !openReserves,
      blocking: false,
    },
  ];
}

/** BR-C-02 warnings that must be acknowledged before Draft → Open (decision "Acknowledge", P3-4). */
export function unacknowledgedBlockingWarnings(claim: ClaimDetail): ValidationIssue[] {
  return claim.validationIssues.filter((i) => i.severity === 'Warning' && i.ruleCode === 'BR-C-02' && !i.isAcknowledged);
}

/** Draft → Open preconditions ([S] §4.2, BR-ST-02, BR-C-02 acknowledgement). */
export function openChecklist(claim: ClaimDetail): ChecklistItem[] {
  return [
    {
      code: 'BR-ST-02',
      label: 'No critical validation issues',
      ok: !claim.validationIssues.some((i) => i.severity === 'Critical'),
      blocking: true,
    },
    { code: 'BR-C-03', label: 'At least one active Claimant party', ok: claim.parties.some((p) => p.isActive && p.role === 'Claimant'), blocking: true },
    { code: 'BR-C-02', label: 'Loss-date warning acknowledged', ok: unacknowledgedBlockingWarnings(claim).length === 0, blocking: true },
  ];
}

/** Transitions that need a free-text reason (Q-07: close, withdraw, reopen). */
export function requiresReason(target: ClaimStatus): boolean {
  return target === 'Closed' || target === 'Withdrawn' || target === 'Reopened';
}

/** Q-29: withdrawal is blocked while reserve approvals are pending. */
export function withdrawChecklist(reserves: ClaimReserves | null): ChecklistItem[] {
  const pending = (reserves?.transactions ?? []).some((t) => t.approvalStatus === 'PendingApproval');
  return [{ code: 'CC-01', label: 'No reserve transactions are waiting for approval', ok: !pending, blocking: true }];
}

/**
 * The signed delta a reserve submission will produce (decision Q-09, R-03), used only by the authority indicator.
 * Add: +amount. Adjust: target − current. Reverse: −current. SubrogationRecoverable uses the inverse sign.
 */
export function reserveDelta(
  component: ReserveComponentType,
  type: ReserveTransactionType,
  amount: number | null,
  currentBalance: number,
): number | null {
  const sign = component === 'SubrogationRecoverable' ? -1 : 1;
  switch (type) {
    case 'Add':
      return amount && amount > 0 ? sign * amount : null;
    case 'Adjust':
      return amount !== null && amount >= 0 ? sign * amount - currentBalance : null;
    case 'Reverse':
      return -currentBalance;
  }
}

/** [S] §13 MIME allowlist and the 50 MB limit, checked before uploading (the API checks again). */
export const DOCUMENT_ALLOWED_TYPES: readonly string[] = [
  'application/pdf',
  'image/jpeg',
  'image/png',
  'application/vnd.openxmlformats-officedocument.wordprocessingml.document',
  'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet',
  'text/plain',
  'text/csv',
];
export const DOCUMENT_ACCEPT = '.pdf,.jpg,.jpeg,.png,.docx,.xlsx,.txt,.csv';
export const DOCUMENT_MAX_BYTES = 50 * 1024 * 1024;

export function documentProblem(file: File): string | null {
  if (!DOCUMENT_ALLOWED_TYPES.includes(file.type.toLowerCase())) {
    return 'File type is not allowed. Allowed types: PDF, JPEG, PNG, DOCX, XLSX, TXT, CSV.';
  }
  if (file.size > DOCUMENT_MAX_BYTES) {
    return 'The file is larger than the 50 MB limit.';
  }
  if (file.size === 0) {
    return 'The file is empty.';
  }
  return null;
}

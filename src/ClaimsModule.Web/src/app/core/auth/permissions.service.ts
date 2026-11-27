import { computed, inject, Injectable } from '@angular/core';
import { ClaimDetail, ClaimStatus, ReserveTransaction, UserRole } from '../api/api.models';
import { SessionStore } from './session.store';

/** Claim statuses in which the claim is locked for everything except document uploads (Q-28). */
export const LOCKED_STATUSES: readonly ClaimStatus[] = ['Closed', 'Withdrawn'];
/** Claim statuses that accept reserve activity (Q-16). */
export const RESERVE_ACTIVE_STATUSES: readonly ClaimStatus[] = ['Draft', 'Open', 'UnderInvestigation', 'PendingPayment'];

/**
 * UI permission rules in one place ([S] §3, BR-ST-04, P3-4). They only decide what is shown or enabled; the API
 * enforces every rule again.
 */
@Injectable({ providedIn: 'root' })
export class PermissionsService {
  private readonly session = inject(SessionStore);

  readonly user = this.session.user;
  readonly role = computed<UserRole | null>(() => this.user()?.role ?? null);
  readonly isSupervisorOrManager = computed(() => this.role() === 'Supervisor' || this.role() === 'Manager');
  readonly isManager = computed(() => this.role() === 'Manager');

  /** [S] §3: approve/reject buttons only appear for supervisors and managers. */
  readonly canApproveReserves = this.isSupervisorOrManager;
  /** BR-ST-04 / Q-05: reopening needs Supervisor or higher. */
  readonly canReopen = this.isSupervisorOrManager;
  /** P3-4: assigning a handler is a Supervisor/Manager action. */
  readonly canAssignHandler = this.isSupervisorOrManager;
  /** [S] §3 / BR-R-05: only a Manager sets the aggregate-limit override. */
  readonly canGrantReserveLimitOverride = this.isManager;

  isMine(userId: string | null | undefined): boolean {
    return !!userId && userId === this.user()?.userId;
  }

  /** Approve/Reject are hidden on the user's own transactions (no self-approval, decision F-3). */
  showDecisionActions(transaction: ReserveTransaction): boolean {
    return this.canApproveReserves() && transaction.approvalStatus === 'PendingApproval' && !this.isMine(transaction.submittedByUserId);
  }

  /** Why the user can't approve a transaction they can see, or null when they can. */
  approvalBlockedReason(transaction: ReserveTransaction): string | null {
    if (transaction.requiredAuthority === 'Manager' && this.role() !== 'Manager') {
      return 'This amount requires Manager authority.';
    }
    return null;
  }

  /** [S] §11.3: retract is for the submitter of a pending transaction. */
  canRetract(transaction: ReserveTransaction): boolean {
    return transaction.approvalStatus === 'PendingApproval' && this.isMine(transaction.submittedByUserId);
  }

  isLocked(claim: ClaimDetail): boolean {
    return LOCKED_STATUSES.includes(claim.status);
  }

  /** P3-4: first link by anyone; relink by the assigned handler or a Supervisor/Manager, only before any reserve exists. */
  canLinkPolicy(claim: ClaimDetail, hasReserveTransactions: boolean): boolean {
    if (this.isLocked(claim)) {
      return false;
    }
    if (!claim.policyId) {
      return true;
    }
    return !hasReserveTransactions && (this.isSupervisorOrManager() || this.isMine(claim.assignedHandlerId));
  }

  /** The transition menu hides Reopen from handlers; every other valid transition is offered to all roles (Q-05). */
  canTransitionTo(target: ClaimStatus): boolean {
    return target !== 'Reopened' || this.canReopen();
  }
}

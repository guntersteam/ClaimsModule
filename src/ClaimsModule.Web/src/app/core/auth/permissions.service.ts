import { computed, inject, Injectable } from '@angular/core';
import { ClaimDetail, ClaimStatus, ReserveTransaction, UserRole } from '../api/api.models';
import { SessionStore } from './session.store';

/** Claim statuses in which the claim is locked for everything except document uploads (Q-28). */
export const LOCKED_STATUSES: readonly ClaimStatus[] = ['Closed', 'Withdrawn'];
/** Claim statuses that accept reserve activity (Q-16). */
export const RESERVE_ACTIVE_STATUSES: readonly ClaimStatus[] = ['Draft', 'Open', 'UnderInvestigation', 'PendingPayment'];

/** UI-only: these rules decide what is shown or enabled; the API enforces every rule again. */
@Injectable({ providedIn: 'root' })
export class PermissionsService {
  private readonly session = inject(SessionStore);

  readonly user = this.session.user;
  readonly role = computed<UserRole | null>(() => this.user()?.role ?? null);
  readonly isSupervisorOrManager = computed(() => this.role() === 'Supervisor' || this.role() === 'Manager');
  readonly isManager = computed(() => this.role() === 'Manager');

  readonly canApproveReserves = this.isSupervisorOrManager;
  readonly canReopen = this.isSupervisorOrManager;
  readonly canAssignHandler = this.isSupervisorOrManager;
  readonly canGrantReserveLimitOverride = this.isManager;

  isMine(userId: string | null | undefined): boolean {
    return !!userId && userId === this.user()?.userId;
  }

  /** Approve/Reject are hidden on the user's own transactions (no self-approval, decision F-3). */
  showDecisionActions(transaction: ReserveTransaction): boolean {
    return this.canApproveReserves() && transaction.approvalStatus === 'PendingApproval' && !this.isMine(transaction.submittedByUserId);
  }

  approvalBlockedReason(transaction: ReserveTransaction): string | null {
    if (transaction.requiredAuthority === 'Manager' && this.role() !== 'Manager') {
      return 'This amount requires Manager authority.';
    }
    return null;
  }

  canRetract(transaction: ReserveTransaction): boolean {
    return transaction.approvalStatus === 'PendingApproval' && this.isMine(transaction.submittedByUserId);
  }

  isLocked(claim: ClaimDetail): boolean {
    return LOCKED_STATUSES.includes(claim.status);
  }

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

import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatSidenavModule } from '@angular/material/sidenav';
import { MatTableModule } from '@angular/material/table';
import { MatTooltipModule } from '@angular/material/tooltip';
import { ReserveTransaction } from '../../../core/api/api.models';
import { PermissionsService, RESERVE_ACTIVE_STATUSES } from '../../../core/auth/permissions.service';
import { BadgeComponent } from '../../../shared/components/badge.component';
import { ConfirmDialogComponent, ConfirmDialogData, ConfirmDialogResult } from '../../../shared/components/confirm-dialog.component';
import { StatePanelComponent } from '../../../shared/components/state-panel.component';
import { approvalTone, postingTone } from '../../../shared/labels';
import { HumanizePipe, UserNamePipe } from '../../../shared/pipes';
import { ClaimDetailStore } from '../claim-detail.store';
import { AddReservePanelComponent } from './add-reserve-panel.component';

const noop = (): void => undefined;

/** The GL job runs in the background (Hangfire); while a posting is pending the tab re-checks for a while. */
const POSTING_POLL_MS = 3000;
const POSTING_POLL_MAX = 40;

/**
 * [S] §11.3 tab 3: summary cards, transaction history, Add Reserve panel, Approve/Reject (Supervisor/Manager only,
 * never on one's own transaction), Retract (submitter), GL posting status with Retry for Failed (P3-5), and the
 * Manager-only aggregate-limit override (BR-R-05).
 */
@Component({
  selector: 'app-reserves-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    CurrencyPipe,
    DatePipe,
    MatButtonModule,
    MatIconModule,
    MatSidenavModule,
    MatTableModule,
    MatTooltipModule,
    BadgeComponent,
    StatePanelComponent,
    AddReservePanelComponent,
    HumanizePipe,
    UserNamePipe,
  ],
  templateUrl: './reserves-tab.component.html',
  styleUrl: './reserves-tab.component.scss',
})
export class ReservesTabComponent {
  readonly highlight = input<string | null>(null);

  protected readonly store = inject(ClaimDetailStore);
  protected readonly permissions = inject(PermissionsService);
  private readonly dialog = inject(MatDialog);

  protected readonly panelOpen = signal(false);
  protected readonly columns = ['date', 'type', 'component', 'amount', 'approval', 'posting', 'submittedBy', 'approvedBy', 'actions'];
  protected readonly approvalTone = approvalTone;
  protected readonly postingTone = postingTone;

  /** Newest first. */
  protected readonly transactions = computed(() =>
    [...(this.store.reserves()?.transactions ?? [])].sort((a, b) => b.submittedAt.localeCompare(a.submittedAt)),
  );

  /** Effective transactions whose GL posting hasn't completed yet. */
  protected readonly awaitingPosting = computed(() =>
    this.transactions().some((t) => (t.approvalStatus === 'Approved' || t.approvalStatus === 'AutoApproved') && t.postingStatus === 'Pending'),
  );
  private polls = 0;

  constructor() {
    effect((onCleanup) => {
      this.store.reserves(); // re-arm after every reload, not only when the flag flips
      if (!this.awaitingPosting() || this.polls >= POSTING_POLL_MAX) {
        return;
      }
      const timer = setTimeout(() => {
        this.polls++;
        this.store.refresh();
      }, POSTING_POLL_MS);
      onCleanup(() => clearTimeout(timer));
    });
  }

  /** Why "Add reserve" is unavailable: locked claim status (Q-16) or no linked policy (BR-C-06). */
  protected readonly addBlockedReason = computed(() => {
    const claim = this.store.claim();
    if (!claim) {
      return 'Loading…';
    }
    if (!RESERVE_ACTIVE_STATUSES.includes(claim.status)) {
      return 'Reserves cannot change on a closed or withdrawn claim.';
    }
    if (!claim.policyId) {
      return 'Link a policy before adding reserves (BR-C-06).';
    }
    return null;
  });

  protected isBusy(action: string, transaction: ReserveTransaction): boolean {
    return this.store.busy() === `${action}:${transaction.reserveTransactionId}`;
  }

  protected approve(transaction: ReserveTransaction): void {
    this.dialog
      .open<ConfirmDialogComponent, ConfirmDialogData>(ConfirmDialogComponent, {
        data: {
          title: 'Approve reserve?',
          message: `${transaction.transactionType} of ${this.money(transaction.amount)} on ${transaction.component}. The GL posting is queued after approval.`,
          confirmText: 'Approve',
        },
      })
      .afterClosed()
      .subscribe((result) => {
        if (result) {
          this.store.approve(transaction.reserveTransactionId).subscribe({ error: noop });
        }
      });
  }

  protected reject(transaction: ReserveTransaction): void {
    this.dialog
      .open<ConfirmDialogComponent, ConfirmDialogData, ConfirmDialogResult>(ConfirmDialogComponent, {
        data: {
          title: 'Reject reserve?',
          message: `${transaction.transactionType} of ${this.money(transaction.amount)} on ${transaction.component}.`,
          confirmText: 'Reject',
          destructive: true,
          reason: { label: 'Rejection reason', required: true, maxLength: 500 },
        },
      })
      .afterClosed()
      .subscribe((result) => {
        if (result?.reason) {
          this.store.reject(transaction.reserveTransactionId, result.reason).subscribe({ error: noop });
        }
      });
  }

  protected retract(transaction: ReserveTransaction): void {
    this.dialog
      .open<ConfirmDialogComponent, ConfirmDialogData>(ConfirmDialogComponent, {
        data: { title: 'Retract reserve?', message: 'Your pending reserve change will be cancelled.', confirmText: 'Retract', destructive: true },
      })
      .afterClosed()
      .subscribe((result) => {
        if (result) {
          this.store.retract(transaction.reserveTransactionId).subscribe({ error: noop });
        }
      });
  }

  protected retry(transaction: ReserveTransaction): void {
    this.store.retryPosting(transaction.reserveTransactionId).subscribe({ error: noop });
  }

  protected grantOverride(): void {
    this.dialog
      .open<ConfirmDialogComponent, ConfirmDialogData>(ConfirmDialogComponent, {
        data: {
          title: 'Grant aggregate-limit override?',
          message:
            'Reserves on this claim may then be approved beyond the $10,000,000 aggregate claim limit (BR-R-05). This is permanent and audited.',
          confirmText: 'Grant override',
        },
      })
      .afterClosed()
      .subscribe((result) => {
        if (result) {
          this.store.grantReserveLimitOverride().subscribe({ error: noop });
        }
      });
  }

  private money(value: number): string {
    return new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD' }).format(value);
  }
}

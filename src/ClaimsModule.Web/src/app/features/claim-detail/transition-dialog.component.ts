import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { startWith } from 'rxjs';
import { ClaimStatus } from '../../core/api/api.models';
import { claimStatusLabel } from '../../shared/labels';
import { ClaimDetailStore } from './claim-detail.store';
import { ChecklistItem, closureChecklist, openChecklist, requiresReason, unacknowledgedBlockingWarnings, withdrawChecklist } from './claim-detail.logic';

export interface TransitionDialogData {
  target: ClaimStatus;
}

export interface TransitionDialogResult {
  reason: string | null;
  acknowledgeOpenReserves: boolean;
}

/** Max length of transition reasons (Claim.MaxReasonLength). */
const MAX_REASON = 500;

/**
 * Confirms a status transition ([S] §11.3 header). Closing shows the CC-01..04 pre-flight checklist; opening shows the
 * BR-C-02 acknowledgement; close, withdraw and reopen ask for a reason (Q-07).
 */
@Component({
  selector: 'app-transition-dialog',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, MatButtonModule, MatCheckboxModule, MatDialogModule, MatFormFieldModule, MatIconModule, MatInputModule],
  template: `
    <h2 mat-dialog-title>{{ title }}</h2>
    <mat-dialog-content>
      @if (checklist().length) {
        <h3 class="checklist-title">{{ data.target === 'Closed' ? 'Pre-flight checklist' : 'Before you continue' }}</h3>
        <ul class="checklist" data-testid="transition-checklist">
          @for (item of checklist(); track item.code) {
            <li [class.ok]="item.ok" [class.fail]="!item.ok && item.blocking" [class.warn]="!item.ok && !item.blocking">
              <mat-icon aria-hidden="true">{{ item.ok ? 'check_circle' : item.blocking ? 'cancel' : 'warning' }}</mat-icon>
              <span>{{ item.label }} <span class="code">({{ item.code }})</span></span>
              <span class="visually-hidden">{{ item.ok ? 'met' : 'not met' }}</span>
            </li>
          }
        </ul>
      }

      @if (pendingAcknowledgements().length) {
        <div class="acknowledge" data-testid="ack-required">
          @for (issue of pendingAcknowledgements(); track issue.issueId) {
            <p>{{ issue.message }}</p>
            <button mat-stroked-button type="button" [disabled]="store.busy() !== null" (click)="acknowledge(issue.issueId)" data-testid="ack-in-dialog">
              Acknowledge warning
            </button>
          }
        </div>
      }

      @if (needsReason) {
        <form [formGroup]="form">
          <mat-form-field class="full-width">
            <mat-label>{{ reasonLabel }}</mat-label>
            <textarea matInput formControlName="reason" rows="3" [maxlength]="maxReason" required data-testid="transition-reason"></textarea>
            <mat-hint align="end">{{ reasonValue().length }} / {{ maxReason }}</mat-hint>
            <mat-error>{{ reasonLabel }} is required.</mat-error>
          </mat-form-field>
          @if (needsOpenReserveConfirmation()) {
            <mat-checkbox formControlName="acknowledgeOpenReserves" data-testid="confirm-open-reserves">
              I confirm closing this claim with open reserve balances (CC-04).
            </mat-checkbox>
          }
        </form>
      }
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button type="button" mat-dialog-close>Cancel</button>
      <button mat-flat-button type="button" [disabled]="!canConfirm()" (click)="confirm()" data-testid="confirm-transition">
        {{ confirmText }}
      </button>
    </mat-dialog-actions>
  `,
  styles: `
    .checklist-title {
      font: var(--mat-sys-title-small);
      margin: 0 0 8px;
    }
    .checklist {
      list-style: none;
      padding: 0;
      margin: 0 0 16px;
      display: grid;
      gap: 6px;
    }
    .checklist li {
      display: flex;
      align-items: center;
      gap: 8px;
    }
    .ok mat-icon { color: var(--tone-success-fg); }
    .fail mat-icon { color: var(--tone-danger-fg); }
    .warn mat-icon { color: var(--tone-warning-fg); }
    .code { color: var(--mat-sys-on-surface-variant); font-size: 12px; }
    .acknowledge {
      background: var(--tone-warning-bg);
      color: var(--tone-warning-fg);
      border-radius: 8px;
      padding: 8px 12px;
      margin-bottom: 16px;
    }
    mat-dialog-content { min-width: min(460px, 80vw); }
  `,
})
export class TransitionDialogComponent {
  protected readonly data = inject<TransitionDialogData>(MAT_DIALOG_DATA);
  protected readonly store = inject(ClaimDetailStore);
  private readonly dialogRef = inject<MatDialogRef<TransitionDialogComponent, TransitionDialogResult>>(MatDialogRef);
  private readonly fb = inject(NonNullableFormBuilder);

  protected readonly maxReason = MAX_REASON;
  protected readonly needsReason = requiresReason(this.data.target);
  protected readonly title = `Change status to ${claimStatusLabel(this.data.target)}`;
  protected readonly confirmText = this.data.target === 'Reopened' ? 'Reopen claim' : `Move to ${claimStatusLabel(this.data.target)}`;
  protected readonly reasonLabel = this.data.target === 'Closed' ? 'Closure reason' : this.data.target === 'Withdrawn' ? 'Withdrawal reason' : 'Reopen reason';

  protected readonly form = this.fb.group({
    reason: this.fb.control('', this.needsReason ? [Validators.required, Validators.pattern(/\S/), Validators.maxLength(MAX_REASON)] : []),
    acknowledgeOpenReserves: this.fb.control(false),
  });
  private readonly formValue = toSignal(this.form.valueChanges.pipe(startWith(this.form.getRawValue())), { requireSync: true });
  protected readonly reasonValue = computed(() => this.formValue().reason ?? '');

  protected readonly checklist = computed<ChecklistItem[]>(() => {
    const claim = this.store.claim();
    if (!claim) {
      return [];
    }
    switch (this.data.target) {
      case 'Closed':
        return closureChecklist(claim, this.store.reserves());
      case 'Open':
        return claim.status === 'Draft' ? openChecklist(claim) : [];
      case 'Withdrawn':
        return withdrawChecklist(this.store.reserves());
      default:
        return [];
    }
  });

  protected readonly pendingAcknowledgements = computed(() => {
    const claim = this.store.claim();
    return claim && this.data.target === 'Open' && claim.status === 'Draft' ? unacknowledgedBlockingWarnings(claim) : [];
  });

  protected readonly needsOpenReserveConfirmation = computed(() => this.checklist().some((i) => i.code === 'CC-04' && !i.ok));

  protected readonly canConfirm = computed(() => {
    const value = this.formValue();
    const blocked = this.checklist().some((i) => i.blocking && !i.ok);
    const reasonOk = !this.needsReason || (value.reason ?? '').trim().length > 0;
    const confirmationOk = !this.needsOpenReserveConfirmation() || !!value.acknowledgeOpenReserves;
    return !blocked && reasonOk && confirmationOk && this.store.busy() === null;
  });

  protected acknowledge(issueId: string): void {
    const claimId = this.store.claimId();
    if (claimId) {
      this.store.acknowledgeIssue(claimId, issueId);
    }
  }

  protected confirm(): void {
    if (!this.canConfirm()) {
      this.form.markAllAsTouched();
      return;
    }
    const value = this.form.getRawValue();
    this.dialogRef.close({
      reason: value.reason.trim() || null,
      acknowledgeOpenReserves: this.needsOpenReserveConfirmation() && value.acknowledgeOpenReserves,
    });
  }
}

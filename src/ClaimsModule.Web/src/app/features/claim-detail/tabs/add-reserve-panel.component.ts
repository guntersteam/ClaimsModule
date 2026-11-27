import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, output, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { startWith } from 'rxjs';
import { newIdempotencyKey } from '../../../core/api/api-config';
import { ApiError } from '../../../core/api/api-error';
import { RESERVE_COMPONENTS, RESERVE_TRANSACTION_TYPES, ReserveComponentType, ReserveTransactionType, SubmitReserveRequest } from '../../../core/api/api.models';
import { NotificationService } from '../../../core/http/notification.service';
import { AuthorityIndicatorComponent } from '../../../shared/components/authority-indicator.component';
import { applyServerErrors, notBlank } from '../../../shared/forms';
import { HumanizePipe } from '../../../shared/pipes';
import { reserveDelta } from '../claim-detail.logic';
import { ClaimDetailStore } from '../claim-detail.store';

const MAX_REASON = 500;

/**
 * [S] §11.3 tab 3 "Add Reserve" slide-in panel: component, type (Add/Adjust/Reverse, Q-09), amount, reason, and the
 * live authority indicator for the resulting delta. Sends an Idempotency-Key, reused when the same submission is retried.
 */
@Component({
  selector: 'app-add-reserve-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    CurrencyPipe,
    ReactiveFormsModule,
    MatButtonModule,
    MatButtonToggleModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatSelectModule,
    AuthorityIndicatorComponent,
    HumanizePipe,
  ],
  template: `
    <form [formGroup]="form" (ngSubmit)="submit()" class="panel" aria-labelledby="add-reserve-title" novalidate>
      <div class="heading">
        <h2 id="add-reserve-title">Add reserve</h2>
        <button mat-icon-button type="button" aria-label="Close" (click)="closed.emit()"><mat-icon>close</mat-icon></button>
      </div>

      <mat-form-field class="full-width">
        <mat-label>Component</mat-label>
        <mat-select formControlName="component" data-testid="reserve-panel-component">
          @for (component of components; track component) {
            <mat-option [value]="component">{{ component | humanize }}</mat-option>
          }
        </mat-select>
      </mat-form-field>
      <p class="muted balance">Current balance: {{ currentBalance() | currency: 'USD' }}</p>

      <mat-button-toggle-group formControlName="transactionType" aria-label="Transaction type" class="types">
        @for (type of types; track type) {
          <mat-button-toggle [value]="type" [attr.data-testid]="'reserve-type-' + type">{{ type }}</mat-button-toggle>
        }
      </mat-button-toggle-group>
      <p class="muted help">{{ typeHelp() }}</p>

      @if (value().transactionType !== 'Reverse') {
        <mat-form-field class="full-width">
          <mat-label>{{ value().transactionType === 'Adjust' ? 'New balance' : 'Amount' }}</mat-label>
          <span matTextPrefix>$&nbsp;</span>
          <input matInput type="number" min="0" step="0.01" formControlName="amount" required data-testid="reserve-panel-amount" />
          @if (form.controls.amount.hasError('server')) {
            <mat-error>{{ form.controls.amount.getError('server') }}</mat-error>
          } @else {
            <mat-error>{{ value().transactionType === 'Adjust' ? 'Enter the new balance (0 or more).' : 'Enter an amount greater than zero.' }}</mat-error>
          }
        </mat-form-field>
      }

      <mat-form-field class="full-width">
        <mat-label>Reason</mat-label>
        <textarea matInput formControlName="changeReason" rows="3" [maxlength]="maxReason" required data-testid="reserve-panel-reason"></textarea>
        @if (form.controls.changeReason.hasError('server')) {
          <mat-error>{{ form.controls.changeReason.getError('server') }}</mat-error>
        } @else {
          <mat-error>A reason is required.</mat-error>
        }
      </mat-form-field>

      @if (delta() === 0) {
        <p class="no-change" role="status">This would not change the balance.</p>
      }
      <app-authority-indicator
        [delta]="delta()"
        [claimNetTotal]="store.reserves()?.netTotal ?? 0"
        [hasLimitOverride]="store.claim()?.reserveLimitOverride ?? false"
        data-testid="reserve-panel-indicator"
      />

      @if (formErrors().length) {
        <div class="errors" role="alert">
          @for (message of formErrors(); track message) {
            <p>{{ message }}</p>
          }
        </div>
      }

      <div class="actions">
        <button mat-button type="button" (click)="closed.emit()">Cancel</button>
        <button mat-flat-button type="submit" [disabled]="store.busy() !== null || delta() === 0" data-testid="reserve-panel-submit">
          {{ store.busy() === 'submit-reserve' ? 'Submitting…' : 'Submit reserve' }}
        </button>
      </div>
    </form>
  `,
  styles: `
    .panel {
      display: block;
      padding: 16px;
      width: min(400px, 90vw);
      box-sizing: border-box;
    }
    .heading {
      display: flex;
      align-items: center;
      justify-content: space-between;
      margin-bottom: 12px;
    }
    h2 {
      font: var(--mat-sys-title-large);
    }
    .balance {
      margin: -4px 0 12px;
    }
    .types {
      margin-bottom: 4px;
    }
    .help {
      margin: 4px 0 12px;
      font-size: 13px;
    }
    .no-change {
      color: var(--tone-warning-fg);
    }
    .errors {
      background: var(--tone-danger-bg);
      color: var(--tone-danger-fg);
      padding: 8px 12px;
      border-radius: 8px;
      margin-top: 12px;
    }
    .actions {
      display: flex;
      justify-content: flex-end;
      gap: 8px;
      margin-top: 16px;
    }
  `,
})
export class AddReservePanelComponent {
  readonly closed = output();
  readonly submitted = output();

  protected readonly store = inject(ClaimDetailStore);
  private readonly notifications = inject(NotificationService);
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly components = RESERVE_COMPONENTS;
  protected readonly types = RESERVE_TRANSACTION_TYPES;
  protected readonly maxReason = MAX_REASON;
  protected readonly formErrors = signal<string[]>([]);
  private lastSubmission: { key: string; body: string } | null = null;

  protected readonly form = this.fb.group({
    component: this.fb.control<ReserveComponentType>('Indemnity'),
    transactionType: this.fb.control<ReserveTransactionType>('Add'),
    amount: this.fb.control<number | null>(null, [Validators.required, Validators.min(0.01)]),
    changeReason: this.fb.control('', [Validators.required, notBlank, Validators.maxLength(MAX_REASON)]),
  });
  protected readonly value = toSignal(this.form.valueChanges.pipe(startWith(this.form.getRawValue())), { requireSync: true });

  protected readonly currentBalance = computed(() => {
    const component = this.value().component;
    return this.store.reserves()?.components.find((c) => c.component === component)?.currentBalance ?? 0;
  });

  protected readonly delta = computed(() => {
    const v = this.value();
    return reserveDelta(v.component ?? 'Indemnity', v.transactionType ?? 'Add', v.amount ?? null, this.currentBalance());
  });

  protected readonly typeHelp = computed(() => {
    switch (this.value().transactionType) {
      case 'Adjust':
        return 'Sets the component to a new balance; the change is the difference from the current balance.';
      case 'Reverse':
        return 'Brings the component balance back to zero.';
      default:
        return 'Increases the component balance by the amount.';
    }
  });

  constructor() {
    // Reverse has no amount (Q-09); Adjust accepts 0 as the new balance; Add needs a positive amount.
    this.form.controls.transactionType.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((type) => {
      const amount = this.form.controls.amount;
      if (type === 'Reverse') {
        amount.disable();
      } else {
        amount.enable();
        amount.setValidators([Validators.required, Validators.min(type === 'Adjust' ? 0 : 0.01)]);
        amount.updateValueAndValidity();
      }
    });
  }

  protected submit(): void {
    this.formErrors.set([]);
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const v = this.form.getRawValue();
    const request: SubmitReserveRequest = {
      component: v.component,
      transactionType: v.transactionType,
      amount: v.transactionType === 'Reverse' ? null : v.amount,
      changeReason: v.changeReason.trim(),
    };
    const body = JSON.stringify(request);
    if (!this.lastSubmission || this.lastSubmission.body !== body) {
      this.lastSubmission = { key: newIdempotencyKey(), body };
    }

    this.store.submitReserve(request, this.lastSubmission.key).subscribe({
      next: (result) => {
        const status = result.transaction.approvalStatus === 'AutoApproved' ? 'auto-approved' : 'submitted for approval';
        this.notifications.success(`Reserve ${status}.`);
        for (const warning of result.warnings) {
          this.notifications.warning(warning.message);
        }
        this.lastSubmission = null;
        this.submitted.emit();
      },
      error: (error: ApiError) => {
        if (error.status === 422) {
          this.formErrors.set(applyServerErrors(error, {
            Amount: this.form.controls.amount,
            ChangeReason: this.form.controls.changeReason,
            Component: this.form.controls.component,
          }));
        }
      },
    });
  }
}

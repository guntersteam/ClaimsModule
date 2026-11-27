import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { catchError, of } from 'rxjs';
import { ReserveAuthorityThresholds } from '../../core/api/api.models';
import { ReferenceDataApi } from '../../core/api/reference-data-api.service';
import { BadgeComponent } from './badge.component';
import { Tone } from '../labels';

interface Indication {
  tone: Tone;
  text: string;
}

/**
 * Live authority indicator ([S] §11.2 step 3, §11.3 tab 3). Display-only: thresholds come from the API
 * (GET /api/reference/reserve-authority-thresholds, decision F-4); the server decides the actual approval status.
 */
@Component({
  selector: 'app-authority-indicator',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [BadgeComponent],
  providers: [CurrencyPipe],
  template: `
    <div class="indicator" aria-live="polite">
      @for (line of indications(); track line.text) {
        <app-badge [tone]="line.tone">{{ line.text }}</app-badge>
      }
    </div>
  `,
  styles: `
    .indicator {
      display: flex;
      flex-wrap: wrap;
      gap: 6px;
      min-height: 24px;
    }
  `,
})
export class AuthorityIndicatorComponent {
  /** The transaction's delta (sign ignored: the tier uses |delta|, Q-10). Null or 0 shows nothing. */
  readonly delta = input<number | null>(null);
  /** Net effective reserves of the claim before this transaction (for the BR-R-05 aggregate hint). */
  readonly claimNetTotal = input<number>(0);
  readonly hasLimitOverride = input<boolean>(false);

  private readonly currency = inject(CurrencyPipe);
  private readonly thresholds = toSignal(
    inject(ReferenceDataApi)
      .reserveAuthorityThresholds()
      .pipe(catchError(() => of(null))),
    { initialValue: null },
  );

  protected readonly indications = computed<Indication[]>(() => {
    const limits = this.thresholds();
    const delta = this.delta();
    if (!limits || delta === null || !Number.isFinite(delta) || delta === 0) {
      return [];
    }
    const lines = [this.tierOf(Math.abs(delta), limits)];
    if (!this.hasLimitOverride() && this.claimNetTotal() + delta > limits.aggregateClaimLimit) {
      lines.push({
        tone: 'warning',
        text: `⚠ Exceeds the ${this.money(limits.aggregateClaimLimit)} aggregate claim limit — approval needs a Manager override`,
      });
    }
    return lines;
  });

  private tierOf(amount: number, limits: ReserveAuthorityThresholds): Indication {
    if (amount <= limits.autoApprovalLimit) {
      return { tone: 'success', text: `✓ Auto-approved (≤ ${this.money(limits.autoApprovalLimit)})` };
    }
    if (amount <= limits.supervisorLimit) {
      return { tone: 'warning', text: '⚠ Supervisor approval required' };
    }
    if (amount <= limits.managerLimit) {
      return { tone: 'warning', text: '⚠ Manager approval required' };
    }
    return { tone: 'danger', text: `⚠ Exceeds the Manager approval limit (${this.money(limits.managerLimit)})` };
  }

  private money(value: number): string {
    return this.currency.transform(value, 'USD', 'symbol', '1.0-0') ?? String(value);
  }
}

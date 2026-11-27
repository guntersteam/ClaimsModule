import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { ClaimStatus } from '../../core/api/api.models';
import { claimStatusLabel, Tone } from '../labels';

/** Small text badge. Colour is never the only signal: the text always states the value. */
@Component({
  selector: 'app-badge',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<span class="badge" [class]="'badge tone-' + tone()"><ng-content /></span>`,
  styles: `
    .badge {
      display: inline-flex;
      align-items: center;
      gap: 4px;
      padding: 2px 10px;
      border-radius: 999px;
      font: var(--mat-sys-label-medium);
      white-space: nowrap;
      line-height: 20px;
    }
    .tone-neutral { background: var(--tone-neutral-bg); color: var(--tone-neutral-fg); }
    .tone-info { background: var(--tone-info-bg); color: var(--tone-info-fg); }
    .tone-success { background: var(--tone-success-bg); color: var(--tone-success-fg); }
    .tone-warning { background: var(--tone-warning-bg); color: var(--tone-warning-fg); }
    .tone-danger { background: var(--tone-danger-bg); color: var(--tone-danger-fg); }
  `,
})
export class BadgeComponent {
  readonly tone = input<Tone>('neutral');
}

/** Claim status chip with the [S] §11.1 colours. */
@Component({
  selector: 'app-status-badge',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<span class="status" [style.background]="background()" [style.color]="foreground()" [attr.data-status]="status()">{{ label() }}</span>`,
  styles: `
    .status {
      display: inline-block;
      padding: 2px 12px;
      border-radius: 999px;
      font: var(--mat-sys-label-large);
      line-height: 22px;
      white-space: nowrap;
    }
  `,
})
export class StatusBadgeComponent {
  readonly status = input.required<ClaimStatus>();

  protected readonly label = computed(() => claimStatusLabel(this.status()));
  protected readonly background = computed(() => `var(--claim-status-${this.status().toLowerCase()})`);
  protected readonly foreground = computed(() => (this.status() === 'Reopened' ? '#1c1b1f' : '#ffffff'));
}

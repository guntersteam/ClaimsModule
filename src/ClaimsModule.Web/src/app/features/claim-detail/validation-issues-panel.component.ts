import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { BadgeComponent } from '../../shared/components/badge.component';
import { UserNamePipe } from '../../shared/pipes';
import { ClaimDetailStore } from './claim-detail.store';

const noop = (): void => undefined;

/**
 * Validation issues of the claim ([S] §5.4, P3-4): severity, rule, message and acknowledgement; warnings can be
 * acknowledged (BR-C-02 must be before Draft → Open) and validation can be re-run.
 */
@Component({
  selector: 'app-validation-issues-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, MatButtonModule, MatIconModule, BadgeComponent, UserNamePipe],
  template: `
    @if (store.claim(); as claim) {
      @if (claim.validationIssues.length) {
        <section class="card issues" aria-labelledby="issues-title" data-testid="validation-issues">
          <div class="heading">
            <h2 id="issues-title">Validation issues</h2>
            <button mat-button type="button" [disabled]="store.busy() !== null" (click)="revalidate()" data-testid="revalidate">
              <mat-icon>refresh</mat-icon>
              Re-validate
            </button>
          </div>
          <ul>
            @for (issue of claim.validationIssues; track issue.issueId) {
              <li [attr.data-testid]="'issue-' + issue.ruleCode">
                <app-badge [tone]="issue.severity === 'Critical' ? 'danger' : 'warning'">{{ issue.severity }}</app-badge>
                <span class="rule">{{ issue.ruleCode }}</span>
                <span class="message">{{ issue.message }}</span>
                @if (issue.isAcknowledged) {
                  <span class="muted ack">
                    <mat-icon aria-hidden="true">done</mat-icon>
                    Acknowledged by {{ issue.acknowledgedByUserId | userName }} · {{ issue.acknowledgedAt | date: 'short' }}
                  </span>
                } @else if (issue.severity === 'Warning') {
                  <button
                    mat-stroked-button
                    type="button"
                    [disabled]="store.busy() !== null"
                    (click)="store.acknowledgeIssue(claim.claimId, issue.issueId)"
                    [attr.data-testid]="'acknowledge-' + issue.ruleCode"
                  >
                    Acknowledge
                  </button>
                }
              </li>
            }
          </ul>
        </section>
      }
    }
  `,
  styles: `
    .issues {
      border-left: 4px solid var(--tone-warning-fg);
    }
    .heading {
      display: flex;
      align-items: center;
      justify-content: space-between;
    }
    h2 {
      font: var(--mat-sys-title-medium);
    }
    ul {
      list-style: none;
      padding: 0;
      margin: 8px 0 0;
      display: grid;
      gap: 8px;
    }
    li {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 8px;
    }
    .rule {
      font: var(--mat-sys-label-large);
    }
    .message {
      flex: 1 1 280px;
    }
    .ack {
      display: inline-flex;
      align-items: center;
      gap: 4px;
    }
  `,
})
export class ValidationIssuesPanelComponent {
  protected readonly store = inject(ClaimDetailStore);

  protected revalidate(): void {
    this.store.validate().subscribe({ error: noop });
  }
}

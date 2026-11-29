import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { Policy } from '../../core/api/models';
import { BadgeComponent } from '../../shared/components/badge.component';
import { PolicySearchComponent } from '../../shared/components/policy-search.component';
import { HumanizePipe } from '../../shared/pipes/humanize.pipe';

export interface LinkPolicyDialogData {
  relink: boolean;
}

@Component({
  selector: 'app-link-policy-dialog',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MatButtonModule, MatDialogModule, PolicySearchComponent, BadgeComponent, HumanizePipe],
  template: `
    <h2 mat-dialog-title>{{ data.relink ? 'Change linked policy' : 'Link policy' }}</h2>
    <mat-dialog-content>
      <p class="muted">
        Validation runs again after linking. A loss date outside the new policy period raises a warning that must be acknowledged before the
        claim can be opened.
      </p>
      <app-policy-search label="Search policy" (selected)="selected.set($event)" />
      @if (selected(); as policy) {
        <p class="choice" data-testid="policy-choice">
          <strong>{{ policy.policyNumber }}</strong> — {{ policy.clientName }}
          <app-badge [tone]="policy.status === 'Active' ? 'success' : 'warning'">{{ policy.status | humanize }}</app-badge>
          <span class="muted">{{ policy.effectiveDate }} → {{ policy.expirationDate }}</span>
        </p>
      }
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button type="button" mat-dialog-close>Cancel</button>
      <button mat-flat-button type="button" [disabled]="!selected()" (click)="dialogRef.close(selected()!)" data-testid="confirm-link-policy">
        Link policy
      </button>
    </mat-dialog-actions>
  `,
  styles: `
    mat-dialog-content {
      min-width: min(520px, 85vw);
    }
    .choice {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 8px;
    }
  `,
})
export class LinkPolicyDialogComponent {
  protected readonly data = inject<LinkPolicyDialogData>(MAT_DIALOG_DATA);
  protected readonly dialogRef = inject<MatDialogRef<LinkPolicyDialogComponent, Policy>>(MatDialogRef);
  protected readonly selected = signal<Policy | null>(null);
}

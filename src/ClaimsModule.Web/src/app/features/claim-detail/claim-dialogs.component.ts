import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatSelectModule } from '@angular/material/select';
import { Policy } from '../../core/api/api.models';
import { UserDirectory } from '../../core/auth/user-directory.service';
import { BadgeComponent } from '../../shared/components/badge.component';
import { PolicySearchComponent } from '../../shared/components/policy-search.component';
import { HumanizePipe } from '../../shared/pipes';

export interface AssignHandlerDialogData {
  currentHandlerId: string | null;
}

/** Assign handler (P3-4/P3-7): pick a user of the organisation from the mock user directory. */
@Component({
  selector: 'app-assign-handler-dialog',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, MatButtonModule, MatDialogModule, MatFormFieldModule, MatSelectModule, HumanizePipe],
  template: `
    <h2 mat-dialog-title>Assign handler</h2>
    <mat-dialog-content>
      <mat-form-field class="full-width">
        <mat-label>Handler</mat-label>
        <mat-select [formControl]="handler" required data-testid="handler-select">
          @for (user of directory.all(); track user.userId) {
            <mat-option [value]="user.userId">{{ user.displayName }} ({{ user.role | humanize }})</mat-option>
          }
        </mat-select>
        <mat-error>Choose a handler.</mat-error>
      </mat-form-field>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button type="button" mat-dialog-close>Cancel</button>
      <button mat-flat-button type="button" [disabled]="handler.invalid" (click)="dialogRef.close(handler.value ?? undefined)" data-testid="confirm-assign">
        Assign
      </button>
    </mat-dialog-actions>
  `,
  styles: `
    mat-dialog-content {
      min-width: min(380px, 80vw);
    }
  `,
})
export class AssignHandlerDialogComponent {
  private readonly data = inject<AssignHandlerDialogData>(MAT_DIALOG_DATA);
  protected readonly directory = inject(UserDirectory);
  protected readonly dialogRef = inject<MatDialogRef<AssignHandlerDialogComponent, string>>(MatDialogRef);
  protected readonly handler = new FormControl<string | null>(this.data.currentHandlerId, Validators.required);
}

export interface LinkPolicyDialogData {
  relink: boolean;
}

/** Link (or relink) a policy after intake (P3-4, BR-C-06); validation re-runs on the server. */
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

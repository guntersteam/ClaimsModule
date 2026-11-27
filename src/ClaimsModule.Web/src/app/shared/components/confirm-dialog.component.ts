import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';

export interface ConfirmDialogData {
  title: string;
  message?: string;
  details?: string[];
  confirmText?: string;
  destructive?: boolean;
  /** Ask for a free-text reason (e.g. reject reason). */
  reason?: { label: string; required: boolean; maxLength: number };
}

export interface ConfirmDialogResult {
  reason: string | null;
}

/** Confirmation for destructive or irreversible actions, optionally collecting a reason. Closes with undefined on cancel. */
@Component({
  selector: 'app-confirm-dialog',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, MatDialogModule, MatButtonModule, MatFormFieldModule, MatInputModule],
  template: `
    <h2 mat-dialog-title>{{ data.title }}</h2>
    <mat-dialog-content>
      @if (data.message) {
        <p>{{ data.message }}</p>
      }
      @if (data.details?.length) {
        <ul>
          @for (detail of data.details; track detail) {
            <li>{{ detail }}</li>
          }
        </ul>
      }
      @if (data.reason; as reason) {
        <mat-form-field class="full-width">
          <mat-label>{{ reason.label }}</mat-label>
          <textarea matInput [formControl]="reasonControl" rows="3" [attr.maxlength]="reason.maxLength" cdkFocusInitial></textarea>
          <mat-hint align="end">{{ reasonControl.value.length }} / {{ reason.maxLength }}</mat-hint>
          @if (reasonControl.hasError('required')) {
            <mat-error>{{ reason.label }} is required.</mat-error>
          }
        </mat-form-field>
      }
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button type="button" mat-dialog-close>Cancel</button>
      <button mat-flat-button type="button" [class.destructive]="data.destructive" (click)="confirm()">
        {{ data.confirmText ?? 'Confirm' }}
      </button>
    </mat-dialog-actions>
  `,
  styles: `
    .destructive {
      --mat-button-filled-container-color: var(--mat-sys-error);
      --mat-button-filled-label-text-color: var(--mat-sys-on-error);
    }
    mat-dialog-content {
      min-width: min(420px, 80vw);
    }
  `,
})
export class ConfirmDialogComponent {
  protected readonly data = inject<ConfirmDialogData>(MAT_DIALOG_DATA);
  private readonly dialogRef = inject<MatDialogRef<ConfirmDialogComponent, ConfirmDialogResult>>(MatDialogRef);
  protected readonly reasonControl = inject(NonNullableFormBuilder).control('', {
    validators: this.data.reason?.required ? [Validators.required, Validators.pattern(/\S/)] : [],
  });

  protected confirm(): void {
    if (this.data.reason && this.reasonControl.invalid) {
      this.reasonControl.markAsTouched();
      return;
    }
    const reason = this.reasonControl.value.trim();
    this.dialogRef.close({ reason: reason.length ? reason : null });
  }
}

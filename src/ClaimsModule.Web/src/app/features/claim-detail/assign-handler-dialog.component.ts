import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatSelectModule } from '@angular/material/select';
import { UserDirectory } from '../../core/auth/user-directory.service';
import { HumanizePipe } from '../../shared/pipes/humanize.pipe';

export interface AssignHandlerDialogData {
  currentHandlerId: string | null;
}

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

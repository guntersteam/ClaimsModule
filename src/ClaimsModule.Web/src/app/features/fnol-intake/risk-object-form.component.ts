import { ChangeDetectionStrategy, Component, effect, inject, input, output, viewChild } from '@angular/core';
import { FormGroupDirective, NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { ASSET_TYPES, AssetType, RiskObjectInput } from '../../core/api/api.models';
import { notBlank } from '../../shared/forms';
import { HumanizePipe } from '../../shared/pipes';
import { FNOL_LIMITS } from './fnol-model';

/** Inline "add risk object" row ([S] §11.2 step 2): asset type, description, damage description, optional reference. */
@Component({
  selector: 'app-risk-object-form',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, MatButtonModule, MatCheckboxModule, MatFormFieldModule, MatInputModule, MatSelectModule, HumanizePipe],
  template: `
    <form [formGroup]="form" (ngSubmit)="submit()" class="row" aria-label="Add risk object">
      <mat-form-field>
        <mat-label>Asset type</mat-label>
        <mat-select formControlName="assetType" required>
          @for (type of assetTypes; track type) {
            <mat-option [value]="type">{{ type | humanize }}</mat-option>
          }
        </mat-select>
      </mat-form-field>
      <mat-form-field class="wide">
        <mat-label>Asset description</mat-label>
        <input matInput formControlName="assetDescription" required [maxlength]="limits.assetDescription" />
        <mat-error>Asset description is required.</mat-error>
      </mat-form-field>
      <mat-form-field class="wide">
        <mat-label>Damage description</mat-label>
        <input matInput formControlName="damageDescription" />
      </mat-form-field>
      <mat-form-field>
        <mat-label>Reference number (optional)</mat-label>
        <input matInput formControlName="assetReference" [maxlength]="limits.assetReference" />
      </mat-form-field>
      <mat-checkbox formControlName="isPrimary">Primary</mat-checkbox>
      <button mat-flat-button type="submit">Add risk object</button>
    </form>
  `,
  styles: `
    .row {
      display: flex;
      flex-wrap: wrap;
      align-items: flex-start;
      gap: 0 12px;
    }
    mat-form-field {
      flex: 1 1 170px;
    }
    .wide {
      flex: 2 1 240px;
    }
    mat-checkbox,
    button {
      margin-top: 8px;
    }
  `,
})
export class RiskObjectFormComponent {
  /** At most one primary risk object per claim (Q-26). */
  readonly primaryTaken = input(false);
  readonly submitted = output<RiskObjectInput>();

  protected readonly assetTypes = ASSET_TYPES;
  protected readonly limits = FNOL_LIMITS;
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly formDirective = viewChild.required(FormGroupDirective);

  protected readonly form = this.fb.group({
    assetType: this.fb.control<AssetType>('Vehicle', Validators.required),
    assetDescription: this.fb.control('', [Validators.required, notBlank, Validators.maxLength(FNOL_LIMITS.assetDescription)]),
    damageDescription: this.fb.control(''),
    assetReference: this.fb.control('', Validators.maxLength(FNOL_LIMITS.assetReference)),
    isPrimary: this.fb.control(false),
  });

  constructor() {
    effect(() => {
      const isPrimary = this.form.controls.isPrimary;
      if (this.primaryTaken()) {
        isPrimary.setValue(false);
        isPrimary.disable();
      } else {
        isPrimary.enable();
      }
    });
  }

  protected submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const v = this.form.getRawValue();
    this.submitted.emit({
      assetType: v.assetType,
      assetDescription: v.assetDescription.trim(),
      damageDescription: v.damageDescription.trim() || null,
      assetReference: v.assetReference.trim() || null,
      isPrimary: v.isPrimary && !this.primaryTaken(),
    });
    this.formDirective().resetForm({ assetType: 'Vehicle' });
  }
}

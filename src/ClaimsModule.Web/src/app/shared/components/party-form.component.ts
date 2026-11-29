import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  inject,
  input,
  OnInit,
  output,
  viewChild,
} from "@angular/core";
import { takeUntilDestroyed } from "@angular/core/rxjs-interop";
import {
  FormGroupDirective,
  NonNullableFormBuilder,
  ReactiveFormsModule,
  Validators,
} from "@angular/forms";
import { MatButtonModule } from "@angular/material/button";
import { MatButtonToggleModule } from "@angular/material/button-toggle";
import { MatFormFieldModule } from "@angular/material/form-field";
import { MatInputModule } from "@angular/material/input";
import { MatSelectModule } from "@angular/material/select";
import {
  PARTY_ROLES,
  PartyInput,
  PartyRole,
  PartyType,
} from "../../core/api/models";
import { ApiError } from "../../core/api/api-error";
import { applyServerErrors, notBlank } from "../forms";
import { HumanizePipe } from "../pipes/humanize.pipe";

/** Name and contact limits of the API (PartyName / ContactDetails). */
export const PARTY_LIMITS = { name: 255, email: 255, phone: 50 } as const;

@Component({
  selector: "app-party-form",
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatButtonToggleModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    HumanizePipe,
  ],
  template: `
    <form
      [formGroup]="form"
      (ngSubmit)="submit()"
      class="party-form"
      aria-label="Add party"
    >
      <mat-form-field>
        <mat-label>Role</mat-label>
        <mat-select formControlName="role" required>
          @for (role of roles; track role) {
            <mat-option [value]="role">{{ role | humanize }}</mat-option>
          }
        </mat-select>
      </mat-form-field>

      <mat-button-toggle-group
        formControlName="partyType"
        aria-label="Party type"
        class="type-toggle"
      >
        <mat-button-toggle value="Person">Person</mat-button-toggle>
        <mat-button-toggle value="Company">Company</mat-button-toggle>
      </mat-button-toggle-group>

      @if (form.controls.partyType.value === "Person") {
        <mat-form-field>
          <mat-label>First name</mat-label>
          <input
            matInput
            formControlName="firstName"
            required
            [maxlength]="limits.name"
            autocomplete="off"
          />
          @if (form.controls.firstName.hasError("server")) {
            <mat-error>{{
              form.controls.firstName.getError("server")
            }}</mat-error>
          } @else {
            <mat-error>First name is required.</mat-error>
          }
        </mat-form-field>
        <mat-form-field>
          <mat-label>Last name</mat-label>
          <input
            matInput
            formControlName="lastName"
            required
            [maxlength]="limits.name"
            autocomplete="off"
          />
          @if (form.controls.lastName.hasError("server")) {
            <mat-error>{{
              form.controls.lastName.getError("server")
            }}</mat-error>
          } @else {
            <mat-error>Last name is required.</mat-error>
          }
        </mat-form-field>
      } @else {
        <mat-form-field class="wide">
          <mat-label>Company name</mat-label>
          <input
            matInput
            formControlName="companyName"
            required
            [maxlength]="limits.name"
            autocomplete="off"
          />
          @if (form.controls.companyName.hasError("server")) {
            <mat-error>{{
              form.controls.companyName.getError("server")
            }}</mat-error>
          } @else {
            <mat-error>Company name is required.</mat-error>
          }
        </mat-form-field>
      }

      <mat-form-field>
        <mat-label>Email</mat-label>
        <input
          matInput
          type="email"
          formControlName="email"
          [maxlength]="limits.email"
          autocomplete="off"
        />
        @if (form.controls.email.hasError("server")) {
          <mat-error>{{ form.controls.email.getError("server") }}</mat-error>
        } @else {
          <mat-error>Enter a valid email address.</mat-error>
        }
      </mat-form-field>
      <mat-form-field>
        <mat-label>Phone</mat-label>
        <input
          matInput
          type="tel"
          formControlName="phone"
          [maxlength]="limits.phone"
          autocomplete="off"
        />
        @if (form.controls.phone.hasError("server")) {
          <mat-error>{{ form.controls.phone.getError("server") }}</mat-error>
        } @else if (form.controls.phone.hasError("pattern")) {
          <mat-error>Enter a valid phone number.</mat-error>
        } @else {
          <mat-error>Phone is too long.</mat-error>
        }
      </mat-form-field>

      <div class="actions">
        @if (cancellable()) {
          <button mat-button type="button" (click)="cancelled.emit()">
            Cancel
          </button>
        }
        <button mat-flat-button type="submit" [disabled]="busy()">
          {{ submitLabel() }}
        </button>
      </div>
    </form>
  `,
  styles: `
    .party-form {
      display: flex;
      flex-wrap: wrap;
      align-items: flex-start;
      gap: 0 12px;
    }
    mat-form-field {
      flex: 1 1 180px;
    }
    .wide {
      flex: 2 1 260px;
    }
    .type-toggle {
      margin-top: 4px;
      margin-bottom: 20px;
    }
    .actions {
      display: flex;
      gap: 8px;
      align-items: center;
      margin-top: 4px;
    }
  `,
})
export class PartyFormComponent implements OnInit {
  readonly submitLabel = input("Add party");
  readonly busy = input(false);
  readonly cancellable = input(false);
  readonly defaultRole = input<PartyRole>("Claimant");
  readonly submitted = output<PartyInput>();
  readonly cancelled = output();

  protected readonly roles = PARTY_ROLES;
  protected readonly limits = PARTY_LIMITS;
  private readonly destroyRef = inject(DestroyRef);
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly formDirective = viewChild.required(FormGroupDirective);

  private readonly PHONE_PATTERN = /^\+?(?:[\s\-()]*\d){7,15}[\s\-()]*$/;

  readonly form = this.fb.group({
    role: this.fb.control<PartyRole>("Claimant", Validators.required),
    partyType: this.fb.control<PartyType>("Person", Validators.required),
    firstName: this.fb.control("", [
      Validators.required,
      notBlank,
      Validators.maxLength(PARTY_LIMITS.name),
    ]),
    lastName: this.fb.control("", [
      Validators.required,
      notBlank,
      Validators.maxLength(PARTY_LIMITS.name),
    ]),
    companyName: this.fb.control({ value: "", disabled: true }, [
      Validators.required,
      notBlank,
      Validators.maxLength(PARTY_LIMITS.name),
    ]),
    email: this.fb.control("", [
      Validators.email,
      Validators.maxLength(PARTY_LIMITS.email),
    ]),
    phone: this.fb.control("", [
      Validators.maxLength(PARTY_LIMITS.phone),
      Validators.pattern(this.PHONE_PATTERN),
    ]),
  });

  ngOnInit(): void {
    this.form.controls.role.setValue(this.defaultRole());
    this.form.controls.partyType.valueChanges
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((type) => this.applyType(type));
  }

  reset(): void {
    this.formDirective().resetForm({
      role: this.defaultRole(),
      partyType: "Person",
    });
    this.applyType("Person");
  }

  showServerErrors(error: ApiError): string[] {
    const c = this.form.controls;
    return applyServerErrors(error, {
      firstName: c.firstName,
      lastName: c.lastName,
      companyName: c.companyName,
      email: c.email,
      phone: c.phone,
      role: c.role,
    });
  }

  protected submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const value = this.form.getRawValue();
    const isPerson = value.partyType === "Person";
    this.submitted.emit({
      role: value.role,
      partyType: value.partyType,
      firstName: isPerson ? value.firstName.trim() : null,
      lastName: isPerson ? value.lastName.trim() : null,
      companyName: isPerson ? null : value.companyName.trim(),
      email: value.email.trim() || null,
      phone: value.phone.trim() || null,
      notes: null,
    });
  }

  private applyType(type: PartyType): void {
    const c = this.form.controls;
    if (type === "Person") {
      c.firstName.enable();
      c.lastName.enable();
      c.companyName.disable();
    } else {
      c.firstName.disable();
      c.lastName.disable();
      c.companyName.enable();
    }
  }
}

import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { AbstractControl, NonNullableFormBuilder, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { MatAutocompleteModule } from '@angular/material/autocomplete';
import { MatButtonModule } from '@angular/material/button';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { MatStepper, MatStepperModule } from '@angular/material/stepper';
import { MatTimepickerModule } from '@angular/material/timepicker';
import { Router } from '@angular/router';
import { catchError, filter, map, of, startWith } from 'rxjs';
import { newIdempotencyKey } from '../../core/api/api-config';
import { ApiError } from '../../core/api/api-error';
import {
  CauseOfLossCode,
  CreateClaimRequest,
  PartyInput,
  Policy,
  RESERVE_COMPONENTS,
  ReserveComponentType,
  RiskObjectInput,
} from '../../core/api/api.models';
import { ClaimsApi } from '../../core/api/claims-api.service';
import { ReferenceDataApi } from '../../core/api/reference-data-api.service';
import { NotificationService } from '../../core/http/notification.service';
import { AuthorityIndicatorComponent } from '../../shared/components/authority-indicator.component';
import { BadgeComponent } from '../../shared/components/badge.component';
import { ConfirmDialogComponent, ConfirmDialogData, ConfirmDialogResult } from '../../shared/components/confirm-dialog.component';
import { PartyFormComponent } from '../../shared/components/party-form.component';
import { PolicySearchComponent } from '../../shared/components/policy-search.component';
import { applyServerErrors, minTrimmedLength, notBlank } from '../../shared/forms';
import { HumanizePipe } from '../../shared/pipes';
import { buildCreateClaimRequest, combineLossDate, FNOL_LIMITS, inForceState, predictedWarnings, stepOfErrorKey } from './fnol-model';
import { RiskObjectFormComponent } from './risk-object-form.component';

/** A policy must be chosen unless "Unknown Policy" is toggled ([S] §11.2 step 1). */
function policyChosen(group: AbstractControl): ValidationErrors | null {
  const value = group.value as { unknownPolicy: boolean; policy: Policy | null };
  return value.unknownPolicy || value.policy ? null : { policyRequired: true };
}

function causeSelected(control: AbstractControl): ValidationErrors | null {
  const value = control.value as CauseOfLossCode | string | null;
  return value && typeof value === 'object' ? null : { causeRequired: true };
}

/** BR-C-01 on the combined loss date and time: not in the future. Set on the date control so mat-error shows it. */
function lossNotInFuture(control: AbstractControl): ValidationErrors | null {
  const time = control.parent?.get('lossTime')?.value as Date | null | undefined;
  const combined = combineLossDate(control.value as Date | null, time ?? null);
  return combined && combined.getTime() > Date.now() ? { future: true } : null;
}

function hasClaimant(control: AbstractControl): ValidationErrors | null {
  return (control.value as PartyInput[]).some((p) => p.role === 'Claimant') ? null : { claimantRequired: true };
}

/**
 * [S] §11.2 FNOL intake: a multi-step reactive form; each step validates before the user can advance; one
 * POST /api/claims call at the end with an Idempotency-Key (P3-3).
 */
@Component({
  selector: 'app-fnol-intake-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    CurrencyPipe,
    DatePipe,
    ReactiveFormsModule,
    MatAutocompleteModule,
    MatButtonModule,
    MatDatepickerModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatSelectModule,
    MatSlideToggleModule,
    MatStepperModule,
    MatTimepickerModule,
    AuthorityIndicatorComponent,
    BadgeComponent,
    PartyFormComponent,
    PolicySearchComponent,
    RiskObjectFormComponent,
    HumanizePipe,
  ],
  templateUrl: './fnol-intake.page.html',
  styleUrl: './fnol-intake.page.scss',
})
export class FnolIntakePage {
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly claimsApi = inject(ClaimsApi);
  private readonly dialog = inject(MatDialog);
  private readonly router = inject(Router);
  private readonly notifications = inject(NotificationService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly stepper = viewChild.required(MatStepper);
  private readonly policySearch = viewChild(PolicySearchComponent);

  protected readonly limits = FNOL_LIMITS;
  protected readonly components = RESERVE_COMPONENTS;
  protected readonly maxLossDate = new Date();

  protected readonly causeCodes = toSignal(
    inject(ReferenceDataApi)
      .causeOfLossCodes()
      .pipe(catchError(() => of([] as CauseOfLossCode[]))),
    { initialValue: [] as CauseOfLossCode[] },
  );

  // ---- Step 1: policy & loss details ----
  readonly lossForm = this.fb.group(
    {
      policy: this.fb.control<Policy | null>(null),
      unknownPolicy: this.fb.control(false),
      lossDay: this.fb.control<Date | null>(null, [Validators.required, lossNotInFuture]),
      lossTime: this.fb.control<Date | null>(null),
      causeOfLoss: this.fb.control<CauseOfLossCode | string | null>(null, causeSelected),
      lossDescription: this.fb.control('', [Validators.required, notBlank, minTrimmedLength(FNOL_LIMITS.descriptionMin)]),
      lossLocation: this.fb.control('', Validators.maxLength(FNOL_LIMITS.location)),
      estimatedLossAmount: this.fb.control<number | null>(null, Validators.min(0)),
    },
    { validators: policyChosen },
  );

  // ---- Step 2: parties & risk objects ----
  readonly partiesForm = this.fb.group({
    parties: this.fb.control<PartyInput[]>([], hasClaimant),
    riskObjects: this.fb.control<RiskObjectInput[]>([]),
  });

  // ---- Step 3: optional initial reserve ----
  readonly reserveForm = this.fb.group({
    enabled: this.fb.control(false),
    component: this.fb.control<ReserveComponentType>('Indemnity', Validators.required),
    amount: this.fb.control<number | null>(null, [Validators.required, Validators.min(0.01)]),
    changeReason: this.fb.control('', Validators.maxLength(FNOL_LIMITS.changeReason)),
  });

  private readonly lossValue = toSignal(this.lossForm.valueChanges.pipe(startWith(null), map(() => this.lossForm.getRawValue())), {
    requireSync: true,
  });
  protected readonly partiesValue = toSignal(
    this.partiesForm.valueChanges.pipe(startWith(null), map(() => this.partiesForm.getRawValue())),
    { requireSync: true },
  );
  protected readonly reserveValue = toSignal(
    this.reserveForm.valueChanges.pipe(startWith(null), map(() => this.reserveForm.getRawValue())),
    { requireSync: true },
  );
  private readonly statusTick = toSignal(
    this.lossForm.statusChanges.pipe(startWith(null)).pipe(map(() => ({}))),
    { requireSync: true },
  );

  protected readonly selectedPolicy = computed(() => this.lossValue().policy);
  protected readonly lossDate = computed(() => combineLossDate(this.lossValue().lossDay, this.lossValue().lossTime));
  protected readonly unknownPolicy = computed(() => this.lossValue().unknownPolicy);
  protected readonly inForce = computed(() => {
    const policy = this.selectedPolicy();
    return policy ? inForceState(policy, this.lossDate()) : null;
  });
  protected readonly descriptionLength = computed(() => this.lossValue().lossDescription.trim().length);
  protected readonly hasClaimant = computed(() => this.partiesValue().parties.some((p) => p.role === 'Claimant'));
  protected readonly primaryTaken = computed(() => this.partiesValue().riskObjects.some((r) => r.isPrimary));
  protected readonly reserveDelta = computed(() => (this.reserveValue().enabled ? this.reserveValue().amount : null));
  protected readonly causeFilter = signal('');
  protected readonly filteredCauses = computed(() => {
    const term = this.causeFilter().toLowerCase();
    return this.causeCodes().filter((c) => !term || c.name.toLowerCase().includes(term) || c.code.toLowerCase().includes(term));
  });

  protected readonly submitting = signal(false);
  protected readonly submitted = signal(false);
  /** Server errors that matched no field, per step, shown at the top of the step. */
  protected readonly stepErrors = signal<[string[], string[], string[]]>([[], [], []]);
  private lastSubmission: { key: string; body: string } | null = null;

  constructor() {
    const c = this.lossForm.controls;
    // The date and time are separate controls (two pickers can't share one control); re-check BR-C-01 when the time changes.
    c.lossTime.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => c.lossDay.updateValueAndValidity());
    // "Unknown Policy" clears the policy and hides the initial reserve (Q-17: reserves need a linked policy).
    c.unknownPolicy.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((unknown) => {
      if (unknown) {
        c.policy.setValue(null);
        this.policySearch()?.clear();
        this.reserveForm.controls.enabled.setValue(false);
      }
    });
    c.causeOfLoss.valueChanges
      .pipe(
        filter((value): value is string => typeof value === 'string'),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((value) => this.causeFilter.set(value));

    // The reserve fields are only validated when the optional reserve is switched on.
    this.reserveForm.controls.enabled.valueChanges.pipe(startWith(false), takeUntilDestroyed(this.destroyRef)).subscribe((enabled) => {
      const r = this.reserveForm.controls;
      for (const control of [r.component, r.amount, r.changeReason]) {
        if (enabled) {
          control.enable({ emitEvent: false });
        } else {
          control.disable({ emitEvent: false });
        }
      }
      this.reserveForm.updateValueAndValidity();
    });
  }

  /** Create Claim is disabled until steps 1 and 2 are valid ([S] §11.2 step 3). */
  protected readonly canSubmit = computed(() => {
    this.statusTick();
    this.partiesValue();
    this.reserveValue();
    return this.lossForm.valid && this.partiesForm.valid && this.reserveForm.valid && !this.submitting();
  });

  protected readonly displayCause = (value: CauseOfLossCode | string | null): string =>
    value && typeof value === 'object' ? `${value.name} (${value.code})` : (value ?? '');

  protected selectPolicy(policy: Policy): void {
    this.lossForm.controls.policy.setValue(policy);
    this.lossForm.controls.unknownPolicy.setValue(false);
  }

  protected clearPolicy(): void {
    this.lossForm.controls.policy.setValue(null);
    this.policySearch()?.clear();
  }

  protected addParty(party: PartyInput, form: PartyFormComponent): void {
    const parties = this.partiesForm.controls.parties;
    parties.setValue([...parties.value, party]);
    parties.markAsDirty();
    form.reset();
  }

  protected removeParty(index: number): void {
    const parties = this.partiesForm.controls.parties;
    parties.setValue(parties.value.filter((_, i) => i !== index));
  }

  protected addRiskObject(riskObject: RiskObjectInput): void {
    const list = this.partiesForm.controls.riskObjects;
    const isFirst = list.value.length === 0;
    list.setValue([...list.value, { ...riskObject, isPrimary: riskObject.isPrimary || isFirst }]);
    list.markAsDirty();
  }

  protected removeRiskObject(index: number): void {
    const list = this.partiesForm.controls.riskObjects;
    list.setValue(list.value.filter((_, i) => i !== index));
  }

  /** True when the user has typed anything that would be lost by leaving (used by the leave guard). */
  hasUnsavedChanges(): boolean {
    return !this.submitted() && (this.lossForm.dirty || this.partiesForm.dirty || this.reserveForm.dirty);
  }

  protected submit(): void {
    if (!this.canSubmit()) {
      this.lossForm.markAllAsTouched();
      return;
    }
    const loss = this.lossForm.getRawValue();
    const reserve = this.reserveForm.getRawValue();
    const request = buildCreateClaimRequest({
      policy: loss.policy,
      unknownPolicy: loss.unknownPolicy,
      lossDate: combineLossDate(loss.lossDay, loss.lossTime) as Date,
      causeOfLoss: loss.causeOfLoss as CauseOfLossCode,
      lossDescription: loss.lossDescription,
      lossLocation: loss.lossLocation,
      estimatedLossAmount: loss.estimatedLossAmount,
      parties: this.partiesForm.controls.parties.value,
      riskObjects: this.partiesForm.controls.riskObjects.value,
      reserve: reserve.enabled && reserve.amount ? { component: reserve.component, amount: reserve.amount, changeReason: reserve.changeReason } : null,
    });

    const warnings = predictedWarnings(loss.policy, loss.unknownPolicy, this.lossDate());
    if (!warnings.length) {
      this.send(request);
      return;
    }
    this.dialog
      .open<ConfirmDialogComponent, ConfirmDialogData, ConfirmDialogResult>(ConfirmDialogComponent, {
        data: {
          title: 'Create claim with warnings?',
          message: 'The claim will be created as a Draft with these warnings:',
          details: warnings,
          confirmText: 'Create claim',
        },
      })
      .afterClosed()
      .subscribe((result) => {
        if (result) {
          this.send(request);
        }
      });
  }

  private send(request: CreateClaimRequest): void {
    // Same submission retried → same key, so a lost response can't create a second claim (P3-3).
    const body = JSON.stringify(request);
    if (!this.lastSubmission || this.lastSubmission.body !== body) {
      this.lastSubmission = { key: newIdempotencyKey(), body };
    }
    this.submitting.set(true);
    this.stepErrors.set([[], [], []]);

    this.claimsApi.create(request, this.lastSubmission.key).subscribe({
      next: (result) => {
        this.submitted.set(true);
        this.notifications.success(`Claim ${result.claimNumber} created.`);
        void this.router.navigate(['/claims', result.claimId]);
      },
      error: (error: ApiError) => {
        this.submitting.set(false);
        if (error.status === 422) {
          this.showServerErrors(error);
        }
      },
    });
  }

  /** [S] §11.2: validation errors inline and at the top of the relevant step; jump to the first step with errors. */
  private showServerErrors(error: ApiError): void {
    const c = this.lossForm.controls;
    const perStep: [string[], string[], string[]] = [[], [], []];
    const stepFields: Record<string, AbstractControl>[] = [
      {
        PolicyId: c.policy,
        LossDate: c.lossDay,
        LossDescription: c.lossDescription,
        CauseOfLossCode: c.causeOfLoss,
        LossLocation: c.lossLocation,
        EstimatedLossAmount: c.estimatedLossAmount,
      },
      {},
      { 'InitialReserve.Amount': this.reserveForm.controls.amount, 'InitialReserve.Component': this.reserveForm.controls.component },
    ];

    for (const [key, messages] of Object.entries(error.fieldErrors)) {
      const step = stepOfErrorKey(key);
      perStep[step].push(...applyServerErrors(new ApiError(422, { errors: { [key]: messages } }, messages[0]), stepFields[step]));
    }
    if (!Object.keys(error.fieldErrors).length) {
      perStep[0].push(error.message);
    }
    this.stepErrors.set(perStep);
    const firstStep = perStep.findIndex((messages, i) => messages.length > 0 || (i === 0 && this.lossForm.invalid));
    this.stepper().selectedIndex = firstStep >= 0 ? firstStep : 0;
  }
}

import { ChangeDetectionStrategy, Component, DestroyRef, effect, inject, input, OnInit, output } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { debounceTime, distinctUntilChanged, map, merge } from 'rxjs';
import { CLAIM_STATUSES, CauseOfLossCode, ClaimStatus, DirectoryUser } from '../../core/api/api.models';
import { toDateOnly } from '../../shared/forms';
import { HumanizePipe } from '../../shared/pipes';
import { ClaimsFilter, EMPTY_FILTER } from './claims-filter';

/** [S] §11.1 filter bar: status (multi), loss date range, assigned handler (dropdown + "Assigned to me", P3-7), cause. */
@Component({
  selector: 'app-claims-filter-bar',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatDatepickerModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatSelectModule,
    MatSlideToggleModule,
    HumanizePipe,
  ],
  template: `
    <form [formGroup]="form" class="filters" role="search" aria-label="Filter claims" (ngSubmit)="$event.preventDefault()">
      <mat-form-field class="search">
        <mat-label>Search</mat-label>
        <mat-icon matPrefix>search</mat-icon>
        <input matInput formControlName="search" placeholder="Claim number or client name" data-testid="filter-search" />
      </mat-form-field>

      <mat-form-field>
        <mat-label>Status</mat-label>
        <mat-select formControlName="statuses" multiple data-testid="filter-status">
          @for (status of statuses; track status) {
            <mat-option [value]="status">{{ status | humanize }}</mat-option>
          }
        </mat-select>
      </mat-form-field>

      <mat-form-field class="dates">
        <mat-label>Loss date</mat-label>
        <mat-date-range-input [rangePicker]="range">
          <input matStartDate formControlName="dateFrom" placeholder="From" aria-label="Loss date from" />
          <input matEndDate formControlName="dateTo" placeholder="To" aria-label="Loss date to" />
        </mat-date-range-input>
        <mat-datepicker-toggle matIconSuffix [for]="range" />
        <mat-date-range-picker #range />
      </mat-form-field>

      <mat-form-field>
        <mat-label>Assigned handler</mat-label>
        <mat-select formControlName="handlerId" data-testid="filter-handler">
          <mat-option [value]="null">Any handler</mat-option>
          @for (user of users(); track user.userId) {
            <mat-option [value]="user.userId">{{ user.displayName }} ({{ user.role | humanize }})</mat-option>
          }
        </mat-select>
      </mat-form-field>

      <mat-slide-toggle formControlName="assignedToMe" class="mine" data-testid="filter-mine">Assigned to me</mat-slide-toggle>

      <mat-form-field>
        <mat-label>Cause of loss</mat-label>
        <mat-select formControlName="causeOfLossCode" data-testid="filter-cause">
          <mat-option [value]="null">Any cause</mat-option>
          @for (code of causeCodes(); track code.code) {
            <mat-option [value]="code.code">{{ code.name }}</mat-option>
          }
        </mat-select>
      </mat-form-field>

      <button mat-button type="button" (click)="reset()" [disabled]="!filtered()">
        <mat-icon>filter_alt_off</mat-icon>
        Clear filters
      </button>
    </form>
  `,
  styles: `
    .filters {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 8px 12px;
    }
    mat-form-field {
      flex: 1 1 170px;
      min-width: 150px;
    }
    .search {
      flex: 2 1 240px;
    }
    .dates {
      flex: 1.5 1 230px;
    }
    .mine {
      margin: 0 4px;
    }
  `,
})
export class ClaimsFilterBarComponent implements OnInit {
  readonly filter = input.required<ClaimsFilter>();
  readonly filtered = input(false);
  readonly users = input<DirectoryUser[]>([]);
  readonly causeCodes = input<CauseOfLossCode[]>([]);
  readonly filterChange = output<ClaimsFilter>();

  protected readonly statuses = CLAIM_STATUSES;
  private readonly destroyRef = inject(DestroyRef);
  private readonly fb = inject(NonNullableFormBuilder);

  protected readonly form = this.fb.group({
    search: this.fb.control(''),
    statuses: this.fb.control<ClaimStatus[]>([]),
    dateFrom: this.fb.control<Date | null>(null),
    dateTo: this.fb.control<Date | null>(null),
    handlerId: this.fb.control<string | null>(null),
    assignedToMe: this.fb.control(false),
    causeOfLossCode: this.fb.control<string | null>(null),
  });

  constructor() {
    // Keep the form in sync with the URL (back/forward navigation, cleared filters).
    effect(() => {
      const f = this.filter();
      this.form.setValue(
        {
          search: f.search,
          statuses: f.statuses,
          dateFrom: f.dateFrom ? parseDay(f.dateFrom) : null,
          dateTo: f.dateTo ? parseDay(f.dateTo) : null,
          handlerId: f.handlerId,
          assignedToMe: f.assignedToMe,
          causeOfLossCode: f.causeOfLossCode,
        },
        { emitEvent: false },
      );
      this.syncHandlerControl(f.assignedToMe);
    });
  }

  ngOnInit(): void {
    const c = this.form.controls;
    const search$ = c.search.valueChanges.pipe(debounceTime(350), distinctUntilChanged());
    const immediate$ = merge(c.statuses.valueChanges, c.handlerId.valueChanges, c.assignedToMe.valueChanges, c.causeOfLossCode.valueChanges);
    // Only emit a date range once it is complete or cleared.
    const dates$ = merge(c.dateFrom.valueChanges, c.dateTo.valueChanges).pipe(
      debounceTime(0),
      map(() => [c.dateFrom.value, c.dateTo.value] as const),
    );

    merge(search$, immediate$, dates$)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        const v = this.form.getRawValue();
        if ((v.dateFrom === null) !== (v.dateTo === null) && v.dateTo === null) {
          return; // range picker: start chosen, waiting for the end date
        }
        this.syncHandlerControl(v.assignedToMe);
        this.filterChange.emit({
          ...this.filter(),
          search: v.search,
          statuses: v.statuses,
          dateFrom: v.dateFrom ? toDateOnly(v.dateFrom) : null,
          dateTo: v.dateTo ? toDateOnly(v.dateTo) : null,
          handlerId: v.assignedToMe ? null : v.handlerId,
          assignedToMe: v.assignedToMe,
          causeOfLossCode: v.causeOfLossCode,
          page: 1,
        });
      });
  }

  protected reset(): void {
    this.filterChange.emit({ ...EMPTY_FILTER, pageSize: this.filter().pageSize });
  }

  private syncHandlerControl(assignedToMe: boolean): void {
    const handler = this.form.controls.handlerId;
    if (assignedToMe && handler.enabled) {
      handler.disable({ emitEvent: false });
    } else if (!assignedToMe && handler.disabled) {
      handler.enable({ emitEvent: false });
    }
  }
}

function parseDay(day: string): Date {
  const [year, month, date] = day.split('-').map(Number);
  return new Date(year, month - 1, date);
}

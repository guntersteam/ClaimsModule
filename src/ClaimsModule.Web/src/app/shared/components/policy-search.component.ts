import { ChangeDetectionStrategy, Component, DestroyRef, inject, input, OnInit, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { MatAutocompleteModule, MatAutocompleteSelectedEvent } from '@angular/material/autocomplete';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { catchError, debounceTime, distinctUntilChanged, filter, finalize, map, of, switchMap, tap } from 'rxjs';
import { Policy } from '../../core/api/api.models';
import { ReferenceDataApi } from '../../core/api/reference-data-api.service';
import { HumanizePipe } from '../pipes';

const MIN_QUERY_LENGTH = 2;

/**
 * Policy typeahead ([S] §11.2 step 1): as the user types a policy number or client name, matching policies from
 * GET /api/policies/search are offered. Stale responses are dropped (switchMap).
 */
@Component({
  selector: 'app-policy-search',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, MatAutocompleteModule, MatFormFieldModule, MatInputModule, MatProgressSpinnerModule, HumanizePipe],
  template: `
    <mat-form-field class="full-width">
      <mat-label>{{ label() }}</mat-label>
      <input matInput [formControl]="query" [matAutocomplete]="auto" autocomplete="off" placeholder="Policy number or client name" />
      @if (loading()) {
        <mat-spinner matSuffix diameter="18" aria-label="Searching policies" />
      }
      <mat-hint>Type at least {{ minLength }} characters</mat-hint>
      <mat-autocomplete #auto="matAutocomplete" [displayWith]="display" (optionSelected)="select($event)">
        @for (policy of results(); track policy.policyId) {
          <mat-option [value]="policy">
            <span class="number">{{ policy.policyNumber }}</span> — {{ policy.clientName }}
            <span class="muted"> · {{ policy.status | humanize }} · {{ policy.effectiveDate }} → {{ policy.expirationDate }}</span>
          </mat-option>
        } @empty {
          @if (searched() && !loading()) {
            <mat-option disabled>No matching policies</mat-option>
          }
        }
      </mat-autocomplete>
    </mat-form-field>
  `,
  styles: `
    .number {
      font-weight: 500;
    }
  `,
})
export class PolicySearchComponent implements OnInit {
  readonly label = input('Search policy');
  readonly selected = output<Policy>();

  protected readonly minLength = MIN_QUERY_LENGTH;
  protected readonly query = new FormControl<string | Policy>('', { nonNullable: true });
  protected readonly results = signal<Policy[]>([]);
  protected readonly loading = signal(false);
  protected readonly searched = signal(false);

  private readonly api = inject(ReferenceDataApi);
  private readonly destroyRef = inject(DestroyRef);

  ngOnInit(): void {
    this.query.valueChanges
      .pipe(
        filter((value): value is string => typeof value === 'string'),
        map((value) => value.trim()),
        debounceTime(300),
        distinctUntilChanged(),
        tap((value) => {
          if (value.length < MIN_QUERY_LENGTH) {
            this.results.set([]);
            this.searched.set(false);
          }
        }),
        filter((value) => value.length >= MIN_QUERY_LENGTH),
        tap(() => this.loading.set(true)),
        switchMap((value) =>
          this.api.searchPolicies(value).pipe(
            catchError(() => of([] as Policy[])),
            finalize(() => this.loading.set(false)),
          ),
        ),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((policies) => {
        this.results.set(policies);
        this.searched.set(true);
      });
  }

  clear(): void {
    this.query.setValue('');
    this.results.set([]);
    this.searched.set(false);
  }

  protected readonly display = (value: Policy | string | null): string =>
    value && typeof value !== 'string' ? `${value.policyNumber} — ${value.clientName}` : (value ?? '');

  protected select(event: MatAutocompleteSelectedEvent): void {
    this.selected.emit(event.option.value as Policy);
  }
}

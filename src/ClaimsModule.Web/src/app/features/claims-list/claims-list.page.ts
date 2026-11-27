import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable, toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatTableModule } from '@angular/material/table';
import { MatTooltipModule } from '@angular/material/tooltip';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { catchError, combineLatest, map, of, switchMap, tap } from 'rxjs';
import { CauseOfLossCode, ClaimSummary, PagedResult } from '../../core/api/api.models';
import { ClaimsApi } from '../../core/api/claims-api.service';
import { ReferenceDataApi } from '../../core/api/reference-data-api.service';
import { SessionStore } from '../../core/auth/session.store';
import { UserDirectory } from '../../core/auth/user-directory.service';
import { StatusBadgeComponent } from '../../shared/components/badge.component';
import { StatePanelComponent } from '../../shared/components/state-panel.component';
import { ClaimsFilterBarComponent } from './claims-filter-bar.component';
import { ClaimsFilter, isFiltered, PAGE_SIZE_OPTIONS, parseFilter, toApiQuery, toQueryParams } from './claims-filter';

type ListState = { kind: 'loading' } | { kind: 'error' } | { kind: 'ready'; result: PagedResult<ClaimSummary> };

/** [S] §11.1 Claims List (dashboard): paginated, filterable; rows open the claim; "Log New Claim" starts FNOL. */
@Component({
  selector: 'app-claims-list-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    CurrencyPipe,
    DatePipe,
    RouterLink,
    MatButtonModule,
    MatIconModule,
    MatPaginatorModule,
    MatTableModule,
    MatTooltipModule,
    StatusBadgeComponent,
    StatePanelComponent,
    ClaimsFilterBarComponent,
  ],
  templateUrl: './claims-list.page.html',
  styleUrl: './claims-list.page.scss',
})
export class ClaimsListPage {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly claimsApi = inject(ClaimsApi);
  private readonly session = inject(SessionStore);
  protected readonly directory = inject(UserDirectory);

  protected readonly columns = ['claimNumber', 'policyNumber', 'clientName', 'lossDate', 'cause', 'status', 'totalReserves'];
  protected readonly pageSizeOptions = PAGE_SIZE_OPTIONS;
  protected readonly causeCodes = toSignal(
    inject(ReferenceDataApi)
      .causeOfLossCodes()
      .pipe(catchError(() => of([] as CauseOfLossCode[]))),
    { initialValue: [] as CauseOfLossCode[] },
  );

  protected readonly filter = toSignal(this.route.queryParamMap.pipe(map(parseFilter)), { requireSync: true });
  protected readonly filtered = computed(() => isFiltered(this.filter()));
  private readonly reload = signal(0);
  protected readonly state = signal<ListState>({ kind: 'loading' });
  protected readonly result = computed(() => {
    const state = this.state();
    return state.kind === 'ready' ? state.result : null;
  });

  constructor() {
    // "Assigned to me" depends on the signed-in user, so a role switch re-queries. switchMap drops stale responses.
    combineLatest([toObservable(this.filter), toObservable(this.session.user), toObservable(this.reload)])
      .pipe(
        tap(() => this.state.set({ kind: 'loading' })),
        switchMap(([filter, user]) =>
          this.claimsApi.list(toApiQuery(filter, user?.userId ?? null)).pipe(
            map((result) => ({ kind: 'ready', result }) as ListState),
            catchError(() => of({ kind: 'error' } as ListState)),
          ),
        ),
        takeUntilDestroyed(),
      )
      .subscribe((state) => this.state.set(state));
  }

  protected applyFilter(filter: ClaimsFilter): void {
    void this.router.navigate([], { relativeTo: this.route, queryParams: toQueryParams(filter), replaceUrl: true });
  }

  protected changePage(event: PageEvent): void {
    this.applyFilter({ ...this.filter(), page: event.pageIndex + 1, pageSize: event.pageSize });
  }

  protected retry(): void {
    this.reload.update((n) => n + 1);
  }

  protected open(claim: ClaimSummary): void {
    void this.router.navigate(['/claims', claim.claimId]);
  }
}

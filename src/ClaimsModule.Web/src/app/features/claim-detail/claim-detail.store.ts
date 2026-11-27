import { computed, DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { catchError, EMPTY, finalize, forkJoin, map, Observable, of, Subject, switchMap, tap, throwError } from 'rxjs';
import { ApiError } from '../../core/api/api-error';
import {
  ChangeStatusRequest,
  ClaimDetail,
  ClaimReserves,
  ClaimStatusResult,
  Party,
  PartyInput,
  ReserveTransaction,
  ReserveTransactionResult,
  SubmitReserveRequest,
  ValidationIssue,
} from '../../core/api/api.models';
import { ClaimsApi } from '../../core/api/claims-api.service';
import { ReservesApi } from '../../core/api/reserves-api.service';
import { NotificationService } from '../../core/http/notification.service';
import { humanize } from '../../shared/labels';

const noop = (): void => undefined;

export type DetailLoadState = 'loading' | 'ready' | 'not-found' | 'error';

/**
 * Route-scoped state of one claim: the detail and its reserves, reloaded together after every successful change.
 * Reloads go through switchMap, so a slower, older response never overwrites newer data.
 */
@Injectable()
export class ClaimDetailStore {
  private readonly claimsApi = inject(ClaimsApi);
  private readonly reservesApi = inject(ReservesApi);
  private readonly notifications = inject(NotificationService);
  private readonly reload$ = new Subject<{ claimId: string; quiet: boolean }>();

  readonly claimId = signal<string | null>(null);
  readonly claim = signal<ClaimDetail | null>(null);
  readonly reserves = signal<ClaimReserves | null>(null);
  readonly loadState = signal<DetailLoadState>('loading');
  /** The action in flight (e.g. 'status', 'approve:{id}'); buttons disable while it is set. */
  readonly busy = signal<string | null>(null);
  /** Bumped after every successful change, so tabs with their own data (documents, audit) refresh. */
  readonly version = signal(0);
  readonly hasReserveTransactions = computed(() => (this.reserves()?.transactions.length ?? 0) > 0);

  constructor() {
    this.reload$
      .pipe(
        tap(({ quiet }) => {
          if (!quiet) {
            this.loadState.set('loading');
          }
        }),
        switchMap(({ claimId }) =>
          forkJoin({ claim: this.claimsApi.get(claimId), reserves: this.reservesApi.get(claimId) }).pipe(
            map((data) => ({ ok: true as const, data })),
            catchError((error: ApiError) => of({ ok: false as const, error })),
          ),
        ),
        takeUntilDestroyed(inject(DestroyRef)),
      )
      .subscribe((result) => {
        if (result.ok) {
          this.claim.set(result.data.claim);
          this.reserves.set(result.data.reserves);
          this.loadState.set('ready');
          this.version.update((v) => v + 1);
        } else if (!this.claim()) {
          this.loadState.set(result.error.status === 404 ? 'not-found' : 'error');
        }
      });
  }

  load(claimId: string): void {
    if (this.claimId() !== claimId) {
      this.claim.set(null);
      this.reserves.set(null);
    }
    this.claimId.set(claimId);
    this.reload$.next({ claimId, quiet: false });
  }

  refresh(): void {
    const claimId = this.claimId();
    if (claimId) {
      this.reload$.next({ claimId, quiet: this.claim() !== null });
    }
  }

  // ---- Claim changes (each reloads the claim on success) ----

  changeStatus(request: ChangeStatusRequest): Observable<ClaimStatusResult> {
    return this.perform('status', this.claimsApi.changeStatus(this.id(), request), `Status changed to ${humanize(request.targetStatus)}.`);
  }

  assignHandler(handlerId: string): Observable<ClaimStatusResult> {
    return this.perform('handler', this.claimsApi.assignHandler(this.id(), handlerId), 'Handler assigned.');
  }

  linkPolicy(policyId: string): Observable<ValidationIssue[]> {
    return this.perform('policy', this.claimsApi.linkPolicy(this.id(), policyId), 'Policy linked and validation re-run.');
  }

  updateNotes(notes: string | null): Observable<void> {
    return this.perform('notes', this.claimsApi.updateNotes(this.id(), notes), 'Notes saved.');
  }

  validate(): Observable<ValidationIssue[]> {
    return this.perform('validate', this.claimsApi.validate(this.id()), 'Validation re-run.');
  }

  /** Fire-and-forget acknowledge (errors are already reported by the error interceptor). */
  acknowledgeIssue(claimId: string, issueId: string): void {
    this.perform(`ack:${issueId}`, this.claimsApi.acknowledgeIssue(claimId, issueId), 'Warning acknowledged.').subscribe({ error: noop });
  }

  grantReserveLimitOverride(): Observable<void> {
    return this.perform('override', this.claimsApi.grantReserveLimitOverride(this.id()), 'Aggregate-limit override granted.');
  }

  addParty(party: PartyInput): Observable<Party> {
    return this.perform('add-party', this.claimsApi.addParty(this.id(), party), 'Party added.');
  }

  removeParty(partyId: string): Observable<void> {
    return this.perform(`remove-party:${partyId}`, this.claimsApi.removeParty(this.id(), partyId), 'Party removed.');
  }

  // ---- Reserve changes ----

  submitReserve(request: SubmitReserveRequest, idempotencyKey: string): Observable<ReserveTransactionResult> {
    return this.perform('submit-reserve', this.reservesApi.submit(this.id(), request, idempotencyKey));
  }

  approve(transactionId: string): Observable<ReserveTransaction> {
    return this.perform(`approve:${transactionId}`, this.reservesApi.approve(this.id(), transactionId), 'Reserve approved.');
  }

  reject(transactionId: string, reason: string): Observable<ReserveTransaction> {
    return this.perform(`reject:${transactionId}`, this.reservesApi.reject(this.id(), transactionId, reason), 'Reserve rejected.');
  }

  retract(transactionId: string): Observable<ReserveTransaction> {
    return this.perform(`retract:${transactionId}`, this.reservesApi.retract(this.id(), transactionId), 'Reserve retracted.');
  }

  retryPosting(transactionId: string): Observable<ReserveTransaction> {
    return this.perform(`retry:${transactionId}`, this.reservesApi.retryPosting(this.id(), transactionId), 'GL posting queued again.');
  }

  /** Documents and other changes made outside the store still need the claim (and its audit) reloaded. */
  changedElsewhere(): void {
    this.refresh();
  }

  private id(): string {
    const id = this.claimId();
    if (!id) {
      throw new Error('No claim loaded.');
    }
    return id;
  }

  /**
   * Runs one change against the API: ignores double submits while another change is in flight, reports success,
   * and reloads the claim afterwards. A 409 (concurrent change) also reloads, so the user sees the current state.
   */
  perform<T>(key: string, request: Observable<T>, successMessage?: string): Observable<T> {
    if (this.busy()) {
      return EMPTY;
    }
    this.busy.set(key);
    return request.pipe(
      tap(() => {
        if (successMessage) {
          this.notifications.success(successMessage);
        }
        this.refresh();
      }),
      catchError((error: ApiError) => {
        if (error.status === 409) {
          this.refresh();
        }
        return throwError(() => error);
      }),
      finalize(() => this.busy.set(null)),
    );
  }
}

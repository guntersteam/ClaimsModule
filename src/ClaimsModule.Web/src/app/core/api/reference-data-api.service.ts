import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { catchError, Observable, shareReplay, throwError } from 'rxjs';
import { API_BASE_URL } from './api-config';
import { CauseOfLossCode, ClaimStatusInfo, DirectoryUser, Policy, ReserveAuthorityThresholds } from './api.models';

/**
 * Reference data ([S] §10.3), the user directory (P3-7) and the authority thresholds (F-4). Static lists are cached
 * for the session; a failed request is not cached, so the next subscriber retries.
 */
@Injectable({ providedIn: 'root' })
export class ReferenceDataApi {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = inject(API_BASE_URL);
  private readonly cache = new Map<string, Observable<unknown>>();

  causeOfLossCodes(): Observable<CauseOfLossCode[]> {
    return this.cached('cause-codes', () => this.http.get<CauseOfLossCode[]>(`${this.baseUrl}/reference/cause-of-loss-codes`));
  }

  claimStatuses(): Observable<ClaimStatusInfo[]> {
    return this.cached('statuses', () => this.http.get<ClaimStatusInfo[]>(`${this.baseUrl}/reference/claim-statuses`));
  }

  reserveAuthorityThresholds(): Observable<ReserveAuthorityThresholds> {
    return this.cached('thresholds', () =>
      this.http.get<ReserveAuthorityThresholds>(`${this.baseUrl}/reference/reserve-authority-thresholds`),
    );
  }

  /** Users of the caller's organisation (all roles); used for the handler filter and to resolve user ids to names. */
  users(): Observable<DirectoryUser[]> {
    return this.cached('users', () => this.http.get<DirectoryUser[]>(`${this.baseUrl}/users/handlers`));
  }

  searchPolicies(query: string): Observable<Policy[]> {
    return this.http.get<Policy[]>(`${this.baseUrl}/policies/search`, { params: new HttpParams().set('q', query) });
  }

  /** Called when the signed-in user changes, because the user directory is organisation-scoped. */
  clearCache(): void {
    this.cache.clear();
  }

  private cached<T>(key: string, load: () => Observable<T>): Observable<T> {
    let entry = this.cache.get(key) as Observable<T> | undefined;
    if (!entry) {
      entry = load().pipe(
        catchError((error: unknown) => {
          this.cache.delete(key);
          return throwError(() => error);
        }),
        shareReplay({ bufferSize: 1, refCount: false }),
      );
      this.cache.set(key, entry);
    }
    return entry;
  }
}

import { HttpClient, HttpHeaders } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL, IDEMPOTENCY_KEY_HEADER } from './api-config';
import { ClaimReserves, ReserveTransaction, ReserveTransactionResult, SubmitReserveRequest } from './api.models';

/** /api/claims/{id}/reserves — [S] §10.2, GL retry (P3-5). */
@Injectable({ providedIn: 'root' })
export class ReservesApi {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = inject(API_BASE_URL);

  get(claimId: string): Observable<ClaimReserves> {
    return this.http.get<ClaimReserves>(this.url(claimId));
  }

  submit(claimId: string, request: SubmitReserveRequest, idempotencyKey: string): Observable<ReserveTransactionResult> {
    return this.http.post<ReserveTransactionResult>(this.url(claimId), request, {
      headers: new HttpHeaders({ [IDEMPOTENCY_KEY_HEADER]: idempotencyKey }),
    });
  }

  approve(claimId: string, transactionId: string): Observable<ReserveTransaction> {
    return this.http.post<ReserveTransaction>(`${this.url(claimId)}/${transactionId}/approve`, {});
  }

  reject(claimId: string, transactionId: string, rejectionReason: string): Observable<ReserveTransaction> {
    return this.http.post<ReserveTransaction>(`${this.url(claimId)}/${transactionId}/reject`, { rejectionReason });
  }

  retract(claimId: string, transactionId: string): Observable<ReserveTransaction> {
    return this.http.post<ReserveTransaction>(`${this.url(claimId)}/${transactionId}/retract`, {});
  }

  retryPosting(claimId: string, transactionId: string): Observable<ReserveTransaction> {
    return this.http.post<ReserveTransaction>(`${this.url(claimId)}/${transactionId}/retry-posting`, {});
  }

  private url(claimId: string): string {
    return `${this.baseUrl}/claims/${claimId}/reserves`;
  }
}

import { HttpClient, HttpHeaders, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL, IDEMPOTENCY_KEY_HEADER } from './api-config';
import {
  AuditEntry,
  ChangeStatusRequest,
  ClaimDetail,
  ClaimListQuery,
  ClaimStatusResult,
  ClaimSummary,
  CreateClaimRequest,
  CreateClaimResult,
  PagedResult,
  Party,
  PartyInput,
  ValidationIssue,
} from './api.models';

/** /api/claims — [S] §10.1 plus the Phase 3 additions (P3-4). */
@Injectable({ providedIn: 'root' })
export class ClaimsApi {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${inject(API_BASE_URL)}/claims`;

  list(query: ClaimListQuery): Observable<PagedResult<ClaimSummary>> {
    let params = new HttpParams().set('page', query.page).set('pageSize', query.pageSize);
    for (const status of query.status ?? []) {
      params = params.append('status', status);
    }
    const optional: [string, string | undefined][] = [
      ['dateFrom', query.dateFrom],
      ['dateTo', query.dateTo],
      ['assignedHandlerId', query.assignedHandlerId],
      ['causeOfLossCode', query.causeOfLossCode],
      ['policyId', query.policyId],
      ['search', query.search?.trim() || undefined],
    ];
    for (const [key, value] of optional) {
      if (value) {
        params = params.set(key, value);
      }
    }
    return this.http.get<PagedResult<ClaimSummary>>(this.baseUrl, { params });
  }

  get(claimId: string): Observable<ClaimDetail> {
    return this.http.get<ClaimDetail>(`${this.baseUrl}/${claimId}`);
  }

  create(request: CreateClaimRequest, idempotencyKey: string): Observable<CreateClaimResult> {
    return this.http.post<CreateClaimResult>(this.baseUrl, request, {
      headers: new HttpHeaders({ [IDEMPOTENCY_KEY_HEADER]: idempotencyKey }),
    });
  }

  changeStatus(claimId: string, request: ChangeStatusRequest): Observable<ClaimStatusResult> {
    return this.http.put<ClaimStatusResult>(`${this.baseUrl}/${claimId}/status`, request);
  }

  assignHandler(claimId: string, handlerId: string): Observable<ClaimStatusResult> {
    return this.http.put<ClaimStatusResult>(`${this.baseUrl}/${claimId}/handler`, { handlerId });
  }

  linkPolicy(claimId: string, policyId: string): Observable<ValidationIssue[]> {
    return this.http.put<ValidationIssue[]>(`${this.baseUrl}/${claimId}/policy`, { policyId });
  }

  updateNotes(claimId: string, notes: string | null): Observable<void> {
    return this.http.put<void>(`${this.baseUrl}/${claimId}/notes`, { notes });
  }

  validate(claimId: string): Observable<ValidationIssue[]> {
    return this.http.post<ValidationIssue[]>(`${this.baseUrl}/${claimId}/validate`, {});
  }

  acknowledgeIssue(claimId: string, issueId: string): Observable<ValidationIssue[]> {
    return this.http.post<ValidationIssue[]>(`${this.baseUrl}/${claimId}/validation-issues/${issueId}/acknowledge`, {});
  }

  grantReserveLimitOverride(claimId: string): Observable<void> {
    return this.http.put<void>(`${this.baseUrl}/${claimId}/reserve-limit-override`, {});
  }

  listAudit(claimId: string, page: number, pageSize: number): Observable<PagedResult<AuditEntry>> {
    const params = new HttpParams().set('page', page).set('pageSize', pageSize);
    return this.http.get<PagedResult<AuditEntry>>(`${this.baseUrl}/${claimId}/audit`, { params });
  }

  addParty(claimId: string, party: PartyInput): Observable<Party> {
    return this.http.post<Party>(`${this.baseUrl}/${claimId}/parties`, party);
  }

  removeParty(claimId: string, partyId: string): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/${claimId}/parties/${partyId}`);
  }
}

import { HttpEventType, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom, Observable } from 'rxjs';
import { API_BASE_URL } from './api-config';
import { CreateClaimRequest } from './api.models';
import { AuthApi } from './auth-api.service';
import { ClaimsApi } from './claims-api.service';
import { DocumentsApi } from './documents-api.service';
import { ReferenceDataApi } from './reference-data-api.service';
import { ReservesApi } from './reserves-api.service';
import { SUPPRESS_ERROR_NOTIFICATION } from '../http/error.interceptor';

describe('API services', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), { provide: API_BASE_URL, useValue: '/api' }],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  describe('ClaimsApi', () => {
    it('lists claims with paging, repeated status params and only the filters that are set', () => {
      TestBed.inject(ClaimsApi)
        .list({ page: 2, pageSize: 50, status: ['Draft', 'Open'], causeOfLossCode: 'COL-FIRE', search: '  CLM-1  ', assignedHandlerId: undefined })
        .subscribe();

      const req = http.expectOne((r) => r.url === '/api/claims');
      expect(req.request.method).toBe('GET');
      expect(req.request.params.getAll('status')).toEqual(['Draft', 'Open']);
      expect(req.request.params.get('page')).toBe('2');
      expect(req.request.params.get('pageSize')).toBe('50');
      expect(req.request.params.get('causeOfLossCode')).toBe('COL-FIRE');
      expect(req.request.params.get('search')).toBe('CLM-1');
      expect(req.request.params.has('assignedHandlerId')).toBe(false);
      expect(req.request.params.has('dateFrom')).toBe(false);
      req.flush({ items: [], page: 2, pageSize: 50, totalCount: 0 });
    });

    it('creates a claim with the Idempotency-Key header', () => {
      const body = { lossDescription: 'x' } as CreateClaimRequest;
      TestBed.inject(ClaimsApi).create(body, 'key-123').subscribe();

      const req = http.expectOne('/api/claims');
      expect(req.request.method).toBe('POST');
      expect(req.request.headers.get('Idempotency-Key')).toBe('key-123');
      expect(req.request.body).toBe(body);
      req.flush({});
    });

    it.each([
      ['changeStatus', (api: ClaimsApi) => api.changeStatus('c1', { targetStatus: 'Closed', reason: 'Done', acknowledgeOpenReserves: true }), 'PUT', '/api/claims/c1/status', { targetStatus: 'Closed', reason: 'Done', acknowledgeOpenReserves: true }],
      ['assignHandler', (api: ClaimsApi) => api.assignHandler('c1', 'u1'), 'PUT', '/api/claims/c1/handler', { handlerId: 'u1' }],
      ['linkPolicy', (api: ClaimsApi) => api.linkPolicy('c1', 'p1'), 'PUT', '/api/claims/c1/policy', { policyId: 'p1' }],
      ['updateNotes', (api: ClaimsApi) => api.updateNotes('c1', 'note'), 'PUT', '/api/claims/c1/notes', { notes: 'note' }],
      ['validate', (api: ClaimsApi) => api.validate('c1'), 'POST', '/api/claims/c1/validate', {}],
      ['acknowledgeIssue', (api: ClaimsApi) => api.acknowledgeIssue('c1', 'i1'), 'POST', '/api/claims/c1/validation-issues/i1/acknowledge', {}],
      ['grantReserveLimitOverride', (api: ClaimsApi) => api.grantReserveLimitOverride('c1'), 'PUT', '/api/claims/c1/reserve-limit-override', {}],
      ['removeParty', (api: ClaimsApi) => api.removeParty('c1', 'p9'), 'DELETE', '/api/claims/c1/parties/p9', null],
    ] as const)('%s calls %s %s', (_name, call, method, url, body) => {
      (call(TestBed.inject(ClaimsApi)) as Observable<unknown>).subscribe();
      const req = http.expectOne(url);
      expect(req.request.method).toBe(method);
      expect(req.request.body).toEqual(body);
      req.flush(null);
    });

    it('pages the audit log', () => {
      TestBed.inject(ClaimsApi).listAudit('c1', 3, 20).subscribe();
      const req = http.expectOne((r) => r.url === '/api/claims/c1/audit');
      expect(req.request.params.get('page')).toBe('3');
      expect(req.request.params.get('pageSize')).toBe('20');
      req.flush({ items: [], page: 3, pageSize: 20, totalCount: 0 });
    });
  });

  describe('ReservesApi', () => {
    it('submits with an Idempotency-Key and decides by transaction', () => {
      const api = TestBed.inject(ReservesApi);
      api.submit('c1', { component: 'Indemnity', transactionType: 'Reverse', amount: null, changeReason: 'Closed out' }, 'k1').subscribe();
      const submit = http.expectOne('/api/claims/c1/reserves');
      expect(submit.request.method).toBe('POST');
      expect(submit.request.headers.get('Idempotency-Key')).toBe('k1');
      expect(submit.request.body).toEqual({ component: 'Indemnity', transactionType: 'Reverse', amount: null, changeReason: 'Closed out' });
      submit.flush({});

      api.reject('c1', 't1', 'Too high').subscribe();
      const reject = http.expectOne('/api/claims/c1/reserves/t1/reject');
      expect(reject.request.body).toEqual({ rejectionReason: 'Too high' });
      reject.flush({});

      for (const [call, action] of [
        [() => api.approve('c1', 't1'), 'approve'],
        [() => api.retract('c1', 't1'), 'retract'],
        [() => api.retryPosting('c1', 't1'), 'retry-posting'],
      ] as const) {
        (call() as Observable<unknown>).subscribe();
        http.expectOne({ method: 'POST', url: `/api/claims/c1/reserves/t1/${action}` }).flush({});
      }
    });
  });

  describe('DocumentsApi', () => {
    it('uploads multipart form data with progress events', async () => {
      const file = new File(['%PDF'], 'report.pdf', { type: 'application/pdf' });
      const events: HttpEventType[] = [];
      TestBed.inject(DocumentsApi)
        .upload('c1', { file, documentType: 'PoliceReport', notes: 'Scan' })
        .subscribe((e) => events.push(e.type));

      const req = http.expectOne('/api/claims/c1/documents');
      const form = req.request.body as FormData;
      expect(req.request.reportProgress).toBe(true);
      expect((form.get('file') as File).name).toBe('report.pdf');
      expect(form.get('documentType')).toBe('PoliceReport');
      expect(form.get('notes')).toBe('Scan');
      req.flush({ documentId: 'd1' });
      expect(events).toContain(HttpEventType.Response);
    });
  });

  describe('ReferenceDataApi', () => {
    it('caches static lists until the cache is cleared', async () => {
      const api = TestBed.inject(ReferenceDataApi);
      const first = firstValueFrom(api.causeOfLossCodes());
      http.expectOne('/api/reference/cause-of-loss-codes').flush([{ code: 'COL-FIRE' }]);
      await first;

      await firstValueFrom(api.causeOfLossCodes()); // served from cache: no request
      http.expectNone('/api/reference/cause-of-loss-codes');

      api.clearCache();
      api.causeOfLossCodes().subscribe();
      http.expectOne('/api/reference/cause-of-loss-codes').flush([]);
    });

    it('does not cache a failed request', async () => {
      const api = TestBed.inject(ReferenceDataApi);
      const failed = firstValueFrom(api.reserveAuthorityThresholds()).catch(() => 'failed');
      http.expectOne('/api/reference/reserve-authority-thresholds').flush(null, { status: 500, statusText: 'Error' });
      expect(await failed).toBe('failed');

      api.reserveAuthorityThresholds().subscribe();
      http.expectOne('/api/reference/reserve-authority-thresholds').flush({ autoApprovalLimit: 10_000 });
    });

    it('searches policies and lists organisation users', () => {
      const api = TestBed.inject(ReferenceDataApi);
      api.searchPolicies('Meridian').subscribe();
      expect(http.expectOne((r) => r.url === '/api/policies/search').request.params.get('q')).toBe('Meridian');
      api.users().subscribe();
      http.expectOne('/api/users/handlers').flush([]);
    });
  });

  describe('AuthApi', () => {
    it('logs in with the username and loads mock users without a global error snackbar', () => {
      const api = TestBed.inject(AuthApi);
      api.login('sam.supervisor').subscribe();
      expect(http.expectOne('/api/auth/mock-login').request.body).toEqual({ username: 'sam.supervisor' });

      api.mockUsers().subscribe();
      const users = http.expectOne('/api/auth/mock-users');
      expect(users.request.context.get(SUPPRESS_ERROR_NOTIFICATION)).toBe(true);
      users.flush([]);
    });
  });
});

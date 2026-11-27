import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideNativeDateAdapter } from '@angular/material/core';
import { provideRouter, Router, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { sessionStub, userDirectoryStub, USERS } from '../../testing/test-data';
import { API_BASE_URL } from '../core/api/api-config';
import { ClaimSummary } from '../core/api/api.models';
import { SessionStore } from '../core/auth/session.store';
import { errorInterceptor } from '../core/http/error.interceptor';
import { NotificationService } from '../core/http/notification.service';
import { ClaimsListPage } from './claims-list/claims-list.page';
import { LoginPage } from './login/login.page';

const notifications = { show: vi.fn(), info: vi.fn(), success: vi.fn(), warning: vi.fn(), error: vi.fn() };

function summary(n: number, overrides: Partial<ClaimSummary> = {}): ClaimSummary {
  return {
    claimId: `id-${n}`,
    claimNumber: `CLM-2026-000000${n}`,
    policyNumber: 'POL-2024-001001',
    clientName: 'Meridian Transport LLC',
    lossDate: '2026-11-24T10:00:00Z',
    causeOfLossCode: 'COL-FIRE',
    causeOfLossName: 'Fire',
    status: 'Open',
    assignedHandlerId: null,
    assignedHandlerName: null,
    reportedDate: '2026-11-25T10:00:00Z',
    totalReserves: 1234.5,
    isSlaBreached: false,
    ...overrides,
  };
}

describe('ClaimsListPage ([S] §11.1)', () => {
  let http: HttpTestingController;
  let harness: RouterTestingHarness;
  let session: ReturnType<typeof sessionStub>;

  beforeEach(async () => {
    session = sessionStub(USERS.handler);
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: 'claims', component: ClaimsListPage }]),
        provideHttpClient(withInterceptors([errorInterceptor])),
        provideHttpClientTesting(),
        provideNativeDateAdapter(),
        { provide: API_BASE_URL, useValue: '/api' },
        { provide: NotificationService, useValue: notifications },
        session.provider,
        userDirectoryStub,
      ],
    });
    http = TestBed.inject(HttpTestingController);
    harness = await RouterTestingHarness.create();
  });

  async function open(url: string) {
    await harness.navigateByUrl(url);
    http.match('/api/reference/cause-of-loss-codes').forEach((r) => r.flush([{ code: 'COL-FIRE', name: 'Fire', perilCategory: 'Property', sortOrder: 1 }]));
    return http.expectOne((r) => r.url === '/api/claims');
  }

  const text = () => (harness.routeNativeElement as HTMLElement).textContent!.replace(/\s+/g, ' ');

  it('shows a loading state, then the paginated table with the §11.1 columns', async () => {
    const request = await open('/claims');
    await harness.fixture.whenStable();
    expect(text()).toContain('Loading claims…');

    request.flush({ items: [summary(1, { isSlaBreached: true }), summary(2, { status: 'Draft', policyNumber: null, clientName: null })], page: 1, pageSize: 20, totalCount: 2 });
    await harness.fixture.whenStable();

    expect(text()).toContain('2 claims');
    const headers = [...harness.routeNativeElement!.querySelectorAll('th')].map((th) => th.textContent!.trim());
    expect(headers).toEqual(['Claim number', 'Policy number', 'Client name', 'Loss date', 'Cause of loss', 'Status', 'Total reserve']);
    expect(text()).toContain('$1,234.50');
    expect(text()).toContain('Unknown policy');
    expect(harness.routeNativeElement!.querySelector('[aria-label="SLA breached"]')).not.toBeNull();
    expect(harness.routeNativeElement!.querySelector('mat-paginator')).not.toBeNull();
  });

  it('sends URL filters to the API and offers to clear them when nothing matches', async () => {
    const request = await open('/claims?status=Open&status=Draft&cause=COL-FIRE&mine=true&page=2&pageSize=50');
    expect(request.request.params.getAll('status')).toEqual(['Open', 'Draft']);
    expect(request.request.params.get('causeOfLossCode')).toBe('COL-FIRE');
    expect(request.request.params.get('assignedHandlerId')).toBe(USERS.handler.userId);
    expect(request.request.params.get('page')).toBe('2');
    expect(request.request.params.get('pageSize')).toBe('50');

    request.flush({ items: [], page: 2, pageSize: 50, totalCount: 0 });
    await harness.fixture.whenStable();
    expect(text()).toContain('No claims match the current filters.');
  });

  it('re-queries "Assigned to me" when the user switches role', async () => {
    (await open('/claims?mine=true')).flush({ items: [], page: 1, pageSize: 20, totalCount: 0 });
    session.current.set(USERS.supervisor);
    await harness.fixture.whenStable();
    expect(http.expectOne((r) => r.url === '/api/claims').request.params.get('assignedHandlerId')).toBe(USERS.supervisor.userId);
  });

  it('shows an error state with retry', async () => {
    (await open('/claims')).flush(null, { status: 500, statusText: 'Error' });
    await harness.fixture.whenStable();
    expect(text()).toContain('Claims could not be loaded.');

    (harness.routeNativeElement!.querySelector('app-state-panel button') as HTMLButtonElement).click();
    await harness.fixture.whenStable();
    http.expectOne((r) => r.url === '/api/claims').flush({ items: [summary(1)], page: 1, pageSize: 20, totalCount: 1 });
    await harness.fixture.whenStable();
    expect(text()).toContain('1 claim');
  });

  it('opens the claim detail when a row is clicked', async () => {
    (await open('/claims')).flush({ items: [summary(7)], page: 1, pageSize: 20, totalCount: 1 });
    await harness.fixture.whenStable();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    (harness.routeNativeElement!.querySelector('[data-testid="claim-row-CLM-2026-0000007"]') as HTMLElement).click();

    expect(navigate).toHaveBeenCalledWith(['/claims', 'id-7']);
  });
});

describe('LoginPage', () => {
  it('lists the mock users and signs in, returning to the requested page', async () => {
    const login = vi.fn().mockReturnValue({ subscribe: (o: { next: () => void }) => o.next() });
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: 'login', component: LoginPage }], withComponentInputBinding()),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: API_BASE_URL, useValue: '/api' },
        { provide: SessionStore, useValue: { login } },
      ],
    });
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/login?returnUrl=%2Fclaims%2Fabc&reason=expired');
    TestBed.inject(HttpTestingController).expectOne('/api/auth/mock-users').flush(Object.values(USERS));
    await harness.fixture.whenStable();

    const element = harness.routeNativeElement as HTMLElement;
    expect(element.textContent).toContain('Your session has expired');
    expect(element.querySelectorAll('[data-testid^="login-"]').length).toBe(4);

    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    (element.querySelector('[data-testid="login-sam.supervisor"]') as HTMLButtonElement).click();

    expect(login).toHaveBeenCalledWith('sam.supervisor');
    expect(navigate).toHaveBeenCalledWith('/claims/abc');
  });

  it('explains when the test users cannot be loaded', async () => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: 'login', component: LoginPage }], withComponentInputBinding()),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: API_BASE_URL, useValue: '/api' },
        { provide: SessionStore, useValue: {} },
      ],
    });
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/login');
    TestBed.inject(HttpTestingController).expectOne('/api/auth/mock-users').flush(null, { status: 404, statusText: 'Not Found' });
    await harness.fixture.whenStable();

    expect((harness.routeNativeElement as HTMLElement).textContent).toContain('mock sign-in disabled');
  });
});

import { HttpClient, HttpContext, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router, UrlTree } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { claim, sessionStub, transaction, USERS } from '../../testing/test-data';
import { API_BASE_URL } from './api/api-config';
import { ApiError } from './api/api-error';
import { authGuard } from './auth/auth.guard';
import { authInterceptor } from './auth/auth.interceptor';
import { PermissionsService } from './auth/permissions.service';
import { SessionStore } from './auth/session.store';
import { errorInterceptor, severityOf, SUPPRESS_ERROR_NOTIFICATION } from './http/error.interceptor';
import { NotificationService } from './http/notification.service';

function setupHttp(user = USERS.handler) {
  const session = sessionStub(user);
  const notifications = { show: vi.fn(), info: vi.fn(), success: vi.fn(), warning: vi.fn(), error: vi.fn() };
  TestBed.configureTestingModule({
    providers: [
      provideRouter([]),
      provideHttpClient(withInterceptors([authInterceptor, errorInterceptor])),
      provideHttpClientTesting(),
      { provide: API_BASE_URL, useValue: '/api' },
      { provide: NotificationService, useValue: notifications },
      session.provider,
    ],
  });
  return { session, notifications, http: TestBed.inject(HttpClient), backend: TestBed.inject(HttpTestingController) };
}

describe('authInterceptor', () => {
  it('adds the Bearer token to API calls only', () => {
    const { http, backend } = setupHttp();
    http.get('/api/claims').subscribe();
    http.get('https://fonts.example/font.css').subscribe();
    http.post('/api/auth/mock-login', {}).subscribe();

    expect(backend.expectOne('/api/claims').request.headers.get('Authorization')).toBe('Bearer test-token');
    expect(backend.expectOne('https://fonts.example/font.css').request.headers.has('Authorization')).toBe(false);
    expect(backend.expectOne('/api/auth/mock-login').request.headers.has('Authorization')).toBe(false);
  });

  it('ends the session on 401 and does not show the generic error snackbar', async () => {
    const { http, backend, session, notifications } = setupHttp();
    const result = firstValueFrom(http.get('/api/claims')).catch((e: unknown) => e);
    backend.expectOne('/api/claims').flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(await result).toBeInstanceOf(ApiError);
    expect(session.current()).toBeNull();
    expect(notifications.info).toHaveBeenCalledWith('Your session has expired. Please sign in again.');
    expect(notifications.show).not.toHaveBeenCalled();
  });
});

describe('errorInterceptor', () => {
  it('turns the [S] §10.4 body into an ApiError and shows it as a warning snackbar', async () => {
    const { http, backend, notifications } = setupHttp();
    const result = firstValueFrom(http.post('/api/claims', {})).then(() => null as unknown as ApiError, (e: unknown) => e as ApiError);
    backend.expectOne('/api/claims').flush(
      { type: 'ValidationError', title: 'One or more validation errors occurred.', status: 422, errors: { LossDate: ['Loss date cannot be in the future.'] }, ruleCodes: ['BR-C-01'] },
      { status: 422, statusText: 'Unprocessable Entity' },
    );

    const error = await result;
    expect(error).toBeInstanceOf(ApiError);
    expect(error.status).toBe(422);
    expect(error.fieldErrors).toEqual({ LossDate: ['Loss date cannot be in the future.'] });
    expect(error.ruleCodes).toEqual(['BR-C-01']);
    expect(notifications.show).toHaveBeenCalledWith('Loss date cannot be in the future.', 'warning');
  });

  it('reports server and network failures as errors, with the trace reference', async () => {
    const { http, backend, notifications } = setupHttp();
    firstValueFrom(http.get('/api/claims')).catch(() => undefined);
    backend.expectOne('/api/claims').flush({ type: 'ServerError', title: 'x', status: 500, traceId: 'trace-1' }, { status: 500, statusText: 'Error' });
    await Promise.resolve();
    expect(notifications.show).toHaveBeenCalledWith('Something went wrong on the server (reference trace-1).', 'error');

    firstValueFrom(http.get('/api/claims')).catch(() => undefined);
    backend.expectOne('/api/claims').error(new ProgressEvent('error'), { status: 0 });
    await Promise.resolve();
    expect(notifications.show).toHaveBeenLastCalledWith('The server could not be reached. Check your connection and try again.', 'error');
  });

  it('stays silent when the caller reports the error itself', async () => {
    const { http, backend, notifications } = setupHttp();
    const context = new HttpContext().set(SUPPRESS_ERROR_NOTIFICATION, true);
    firstValueFrom(http.get('/api/auth/mock-users', { context })).catch(() => undefined);
    backend.expectOne('/api/auth/mock-users').flush(null, { status: 404, statusText: 'Not Found' });
    await Promise.resolve();
    expect(notifications.show).not.toHaveBeenCalled();
  });

  it('maps statuses to severities', () => {
    expect([0, 403, 500, 503].map(severityOf)).toEqual(['error', 'error', 'error', 'error']);
    expect([400, 404, 409, 422].map(severityOf)).toEqual(['warning', 'warning', 'warning', 'warning']);
  });
});

describe('authGuard', () => {
  it('lets a signed-in user through and sends others to /login with the return URL', () => {
    const signedIn = sessionStub(USERS.handler);
    TestBed.configureTestingModule({ providers: [provideRouter([]), signedIn.provider] });
    const run = (url: string) => TestBed.runInInjectionContext(() => authGuard({} as never, { url } as never));

    expect(run('/claims')).toBe(true);
    signedIn.current.set(null);
    const redirect = run('/claims/abc?tab=reserves') as UrlTree;
    expect(TestBed.inject(Router).serializeUrl(redirect)).toBe('/login?returnUrl=%2Fclaims%2Fabc%3Ftab%3Dreserves');
  });
});

describe('SessionStore', () => {
  beforeEach(() => sessionStorage.clear());
  afterEach(() => vi.useRealTimers());

  function setup() {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting(), { provide: API_BASE_URL, useValue: '/api' }],
    });
    return { store: TestBed.inject(SessionStore), backend: TestBed.inject(HttpTestingController), router: TestBed.inject(Router) };
  }

  it('stores the session after mock login and restores it after a reload', () => {
    const { store, backend } = setup();
    store.login('sam.supervisor').subscribe();
    backend.expectOne('/api/auth/mock-login').flush({ accessToken: 'jwt', expiresAt: new Date(Date.now() + 60_000).toISOString(), user: USERS.supervisor });

    expect(store.user()?.role).toBe('Supervisor');
    expect(store.token()).toBe('jwt');
    expect(JSON.parse(sessionStorage.getItem('claims.session')!).user.username).toBe('sam.supervisor');
  });

  it('signs out when the token expires', () => {
    vi.useFakeTimers();
    const { store, backend, router } = setup();
    const navigate = vi.spyOn(router, 'navigate').mockResolvedValue(true);
    store.login('hannah.handler').subscribe();
    backend.expectOne('/api/auth/mock-login').flush({ accessToken: 'jwt', expiresAt: new Date(Date.now() + 5_000).toISOString(), user: USERS.handler });

    vi.advanceTimersByTime(5_001);

    expect(store.isAuthenticated()).toBe(false);
    expect(sessionStorage.getItem('claims.session')).toBeNull();
    expect(navigate).toHaveBeenCalledWith(['/login'], expect.objectContaining({ queryParams: expect.objectContaining({ reason: 'expired' }) }));
  });

  it('gives no token for an expired stored session', () => {
    sessionStorage.setItem('claims.session', JSON.stringify({ token: 'old', expiresAt: '2000-01-01T00:00:00Z', user: USERS.handler }));
    const { store } = setup();
    expect(store.token()).toBeNull();
    expect(store.hasExpiredSession()).toBe(true);
  });
});

describe('PermissionsService', () => {
  function as(user = USERS.handler) {
    const session = sessionStub(user);
    TestBed.configureTestingModule({ providers: [session.provider] });
    return { permissions: TestBed.inject(PermissionsService), session };
  }

  it('shows approve/reject only to supervisors and managers, never on their own transaction ([S] §3)', () => {
    const pending = transaction({ submittedByUserId: USERS.handler.userId });
    const { permissions, session } = as(USERS.handler);
    expect(permissions.showDecisionActions(pending)).toBe(false);

    session.current.set(USERS.supervisor);
    expect(permissions.showDecisionActions(pending)).toBe(true);
    expect(permissions.showDecisionActions(transaction({ submittedByUserId: USERS.supervisor.userId }))).toBe(false);
    expect(permissions.showDecisionActions(transaction({ approvalStatus: 'Approved' }))).toBe(false);
  });

  it('explains when a supervisor lacks the authority for a Manager-tier amount', () => {
    const managerTier = transaction({ requiredAuthority: 'Manager', amount: 150_000 });
    const { permissions, session } = as(USERS.supervisor);
    expect(permissions.approvalBlockedReason(managerTier)).toBe('This amount requires Manager authority.');
    session.current.set(USERS.manager);
    expect(permissions.approvalBlockedReason(managerTier)).toBeNull();
  });

  it('lets only the submitter retract a pending transaction', () => {
    const { permissions } = as(USERS.handler);
    expect(permissions.canRetract(transaction({ submittedByUserId: USERS.handler.userId }))).toBe(true);
    expect(permissions.canRetract(transaction({ submittedByUserId: USERS.otherHandler.userId }))).toBe(false);
    expect(permissions.canRetract(transaction({ approvalStatus: 'Approved' }))).toBe(false);
  });

  it('gates reopen, handler assignment and the limit override by role', () => {
    const { permissions, session } = as(USERS.handler);
    expect([permissions.canTransitionTo('Reopened'), permissions.canAssignHandler(), permissions.canGrantReserveLimitOverride()]).toEqual([false, false, false]);
    expect(permissions.canTransitionTo('Closed')).toBe(true);
    session.current.set(USERS.supervisor);
    expect([permissions.canTransitionTo('Reopened'), permissions.canAssignHandler(), permissions.canGrantReserveLimitOverride()]).toEqual([true, true, false]);
    session.current.set(USERS.manager);
    expect(permissions.canGrantReserveLimitOverride()).toBe(true);
  });

  it('allows the first policy link to anyone and relinks only to the assigned handler or Supervisor+, before reserves exist (P3-4)', () => {
    const { permissions, session } = as(USERS.otherHandler);
    expect(permissions.canLinkPolicy(claim({ policyId: null }), false)).toBe(true);
    expect(permissions.canLinkPolicy(claim(), false)).toBe(false); // assigned to Hannah
    session.current.set(USERS.handler);
    expect(permissions.canLinkPolicy(claim(), false)).toBe(true);
    expect(permissions.canLinkPolicy(claim(), true)).toBe(false);
    session.current.set(USERS.supervisor);
    expect(permissions.canLinkPolicy(claim({ assignedHandlerId: null }), false)).toBe(true);
    expect(permissions.canLinkPolicy(claim({ status: 'Closed' }), false)).toBe(false);
  });
});

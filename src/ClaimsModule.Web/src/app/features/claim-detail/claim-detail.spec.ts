import { HttpEventType, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { provideRouter } from '@angular/router';
import { claim, closeAnimation, reserves, sessionStub, transaction, userDirectoryStub, USERS } from '../../../testing/test-data';
import { API_BASE_URL } from '../../core/api/api-config';
import { ClaimDetail, ClaimReserves, MockUser } from '../../core/api/api.models';
import { errorInterceptor } from '../../core/http/error.interceptor';
import { NotificationService } from '../../core/http/notification.service';
import { ClaimDetailStore } from './claim-detail.store';
import { PartiesTabComponent } from './tabs/parties-tab.component';
import { ReservesTabComponent } from './tabs/reserves-tab.component';
import { UploadDocumentDialogComponent } from './tabs/upload-document-dialog.component';
import { TransitionDialogComponent } from './transition-dialog.component';

const notifications = { show: vi.fn(), success: vi.fn(), info: vi.fn(), warning: vi.fn(), error: vi.fn() };

function configure(user: MockUser, extra: unknown[] = []) {
  const session = sessionStub(user);
  TestBed.configureTestingModule({
    providers: [
      provideRouter([]),
      provideHttpClient(withInterceptors([errorInterceptor])),
      provideHttpClientTesting(),
      { provide: API_BASE_URL, useValue: '/api' },
      { provide: NotificationService, useValue: notifications },
      ClaimDetailStore,
      session.provider,
      userDirectoryStub,
      ...extra,
    ],
  });
  return { session, http: TestBed.inject(HttpTestingController), store: TestBed.inject(ClaimDetailStore) };
}

/** Loads the claim into the real store through the (mocked) API. */
function load(http: HttpTestingController, store: ClaimDetailStore, detail: ClaimDetail, data: ClaimReserves) {
  store.load(detail.claimId);
  http.expectOne(`/api/claims/${detail.claimId}`).flush(detail);
  http.expectOne(`/api/claims/${detail.claimId}/reserves`).flush(data);
}

const testId = (fixture: ComponentFixture<unknown>, id: string) => (fixture.nativeElement as HTMLElement).querySelector(`[data-testid="${id}"]`) as HTMLButtonElement | null;

afterEach(() => document.querySelectorAll('.cdk-overlay-container').forEach((e) => (e.innerHTML = '')));

describe('Reserves tab ([S] §11.3 tab 3, §3 role gating)', () => {
  const pending = transaction({ reserveTransactionId: 'pending-1', submittedByUserId: USERS.handler.userId });

  async function render(user: MockUser, txns = [pending], detail = claim()) {
    const ctx = configure(user);
    load(ctx.http, ctx.store, detail, reserves(txns));
    const fixture = TestBed.createComponent(ReservesTabComponent);
    await fixture.whenStable();
    return { ...ctx, fixture };
  }

  it('hides Approve/Reject from handlers and shows Retract to the submitter', async () => {
    const { fixture } = await render(USERS.handler);
    expect(testId(fixture, 'approve-pending-1')).toBeNull();
    expect(testId(fixture, 'reject-pending-1')).toBeNull();
    expect(testId(fixture, 'retract-pending-1')).not.toBeNull();
    expect(fixture.nativeElement.textContent).toContain('pending approval');
  });

  it('shows Approve/Reject to a supervisor on someone else\'s transaction, but not Retract', async () => {
    const { fixture } = await render(USERS.supervisor);
    expect(testId(fixture, 'approve-pending-1')?.disabled).toBe(false);
    expect(testId(fixture, 'reject-pending-1')).not.toBeNull();
    expect(testId(fixture, 'retract-pending-1')).toBeNull();
  });

  it('never offers Approve on the user\'s own transaction (no self-approval)', async () => {
    const own = transaction({ reserveTransactionId: 'own-1', submittedByUserId: USERS.supervisor.userId });
    const { fixture } = await render(USERS.supervisor, [own]);
    expect(testId(fixture, 'approve-own-1')).toBeNull();
    expect(testId(fixture, 'retract-own-1')).not.toBeNull();
  });

  it('disables Approve for a supervisor on a Manager-tier amount', async () => {
    const big = transaction({ reserveTransactionId: 'big-1', amount: 150_000, requiredAuthority: 'Manager' });
    const { fixture } = await render(USERS.supervisor, [big]);
    expect(testId(fixture, 'approve-big-1')?.disabled).toBe(true);
  });

  it('approves after confirmation, then reloads the claim and reserves', async () => {
    const { fixture, http } = await render(USERS.supervisor);
    testId(fixture, 'approve-pending-1')!.click();
    await fixture.whenStable();
    const confirm = [...document.querySelectorAll('mat-dialog-container button')].find((b) => b.textContent?.trim() === 'Approve') as HTMLButtonElement;
    confirm.click();
    await closeAnimation(fixture);

    http.expectOne({ method: 'POST', url: '/api/claims/claim-1/reserves/pending-1/approve' }).flush(transaction({ approvalStatus: 'Approved' }));
    http.expectOne('/api/claims/claim-1').flush(claim());
    http.expectOne('/api/claims/claim-1/reserves').flush(reserves([transaction({ reserveTransactionId: 'pending-1', approvalStatus: 'Approved', approvedByUserId: USERS.supervisor.userId })], 50_000));
    await fixture.whenStable();

    expect(notifications.success).toHaveBeenCalledWith('Reserve approved.');
    expect(fixture.nativeElement.textContent).toContain('Sam Supervisor');
  });

  it('offers Retry only for Failed postings and sends one request even when clicked twice', async () => {
    const failed = transaction({ reserveTransactionId: 'failed-1', approvalStatus: 'AutoApproved', postingStatus: 'Failed', amount: 2_000 });
    const { fixture, http } = await render(USERS.handler, [failed]);
    const retry = testId(fixture, 'retry-failed-1')!;
    retry.click();
    retry.click();
    http.expectOne({ method: 'POST', url: '/api/claims/claim-1/reserves/failed-1/retry-posting' }).flush(failed);
    http.expectOne('/api/claims/claim-1').flush(claim());
    http.expectOne('/api/claims/claim-1/reserves').flush(reserves([failed]));
  });

  it('blocks Add reserve without a linked policy (BR-C-06) and shows the override action to Managers only', async () => {
    const noPolicy = await render(USERS.manager, [], claim({ policyId: null, policyNumber: null }));
    expect(testId(noPolicy.fixture, 'add-reserve')?.disabled).toBe(true);
    expect(testId(noPolicy.fixture, 'grant-override')).not.toBeNull();
  });
});

describe('Transition dialog ([S] §11.3 header, §4.3)', () => {
  function render(target: 'Closed' | 'Open' | 'Withdrawn', detail: ClaimDetail, data: ClaimReserves) {
    const close = vi.fn();
    const store = {
      claim: signal(detail),
      reserves: signal(data),
      busy: signal<string | null>(null),
      claimId: signal(detail.claimId),
      acknowledgeIssue: vi.fn(),
    };
    TestBed.configureTestingModule({
      providers: [
        { provide: MAT_DIALOG_DATA, useValue: { target } },
        { provide: MatDialogRef, useValue: { close } },
        { provide: ClaimDetailStore, useValue: store },
      ],
    });
    const fixture = TestBed.createComponent(TransitionDialogComponent);
    return { fixture, close, store };
  }

  it('blocks closing while a reserve approval is pending (CC-01)', async () => {
    const { fixture } = render('Closed', claim(), reserves([transaction()]));
    await fixture.whenStable();
    expect(fixture.nativeElement.textContent).toContain('Pre-flight checklist');
    expect(testId(fixture, 'confirm-transition')?.disabled).toBe(true);
  });

  it('requires a reason and an explicit confirmation to close with open reserves (CC-04)', async () => {
    const { fixture, close } = render('Closed', claim(), reserves([transaction({ approvalStatus: 'Approved' })], 5_000));
    await fixture.whenStable();
    const confirm = () => testId(fixture, 'confirm-transition')!;
    expect(confirm().disabled).toBe(true);

    const reason = fixture.nativeElement.querySelector('[data-testid="transition-reason"]') as HTMLTextAreaElement;
    reason.value = 'Settled with the claimant';
    reason.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    expect(confirm().disabled).toBe(true); // CC-04 confirmation still missing

    (fixture.nativeElement.querySelector('[data-testid="confirm-open-reserves"] input') as HTMLInputElement).click();
    await fixture.whenStable();
    confirm().click();
    expect(close).toHaveBeenCalledWith({ reason: 'Settled with the claimant', acknowledgeOpenReserves: true });
  });

  it('asks to acknowledge the BR-C-02 warning before Draft → Open', async () => {
    const warning = { issueId: 'i-1', ruleCode: 'BR-C-02', severity: 'Warning' as const, field: 'LossDate', message: 'Loss date outside the policy period.', isAcknowledged: false, acknowledgedAt: null, acknowledgedByUserId: null };
    const { fixture, store } = render('Open', claim({ status: 'Draft', validationIssues: [warning] }), reserves());
    await fixture.whenStable();
    expect(testId(fixture, 'confirm-transition')?.disabled).toBe(true);

    testId(fixture, 'ack-in-dialog')!.click();
    expect(store.acknowledgeIssue).toHaveBeenCalledWith('claim-1', 'i-1');

    store.claim.set(claim({ status: 'Draft', validationIssues: [{ ...warning, isAcknowledged: true }] }));
    await fixture.whenStable();
    expect(testId(fixture, 'confirm-transition')?.disabled).toBe(false);
  });
});

describe('Parties tab ([S] §11.3 tab 2)', () => {
  it('disables removing the last active Claimant (BR-P-01) and adds a party through the API', async () => {
    const { http, store } = configure(USERS.handler);
    load(http, store, claim(), reserves());
    const fixture = TestBed.createComponent(PartiesTabComponent);
    await fixture.whenStable();

    expect(testId(fixture, 'remove-party-party-1')?.disabled).toBe(true);

    testId(fixture, 'add-party')!.click();
    await fixture.whenStable();
    const form = fixture.nativeElement.querySelector('app-party-form form') as HTMLFormElement;
    const company = form.querySelectorAll('mat-button-toggle button')[1] as HTMLButtonElement;
    company.click();
    await fixture.whenStable();
    const input = form.querySelector('input[formcontrolname="companyName"]') as HTMLInputElement;
    input.value = 'Acme Insurance Brokers';
    input.dispatchEvent(new Event('input'));
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();

    const add = http.expectOne({ method: 'POST', url: '/api/claims/claim-1/parties' });
    expect(add.request.body).toEqual(expect.objectContaining({ role: 'Witness', partyType: 'Company', companyName: 'Acme Insurance Brokers', firstName: null }));
  });
});

describe('Upload document dialog ([S] §11.3 tab 4, §13)', () => {
  function render() {
    const close = vi.fn();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: API_BASE_URL, useValue: '/api' },
        { provide: MAT_DIALOG_DATA, useValue: { claimId: 'claim-1' } },
        { provide: MatDialogRef, useValue: { close } },
      ],
    });
    const fixture = TestBed.createComponent(UploadDocumentDialogComponent);
    return { fixture, close, http: TestBed.inject(HttpTestingController) };
  }

  function choose(fixture: ComponentFixture<unknown>, file: File) {
    const input = fixture.nativeElement.querySelector('[data-testid="document-file"]') as HTMLInputElement;
    Object.defineProperty(input, 'files', { value: { item: () => file, length: 1 }, configurable: true });
    input.dispatchEvent(new Event('change'));
  }

  it('rejects a file type outside the allowlist before uploading', async () => {
    const { fixture, http } = render();
    choose(fixture, new File(['MZ'], 'setup.exe', { type: 'application/x-msdownload' }));
    await fixture.whenStable();
    expect(fixture.nativeElement.textContent).toContain('File type is not allowed');
    expect(testId(fixture, 'upload-submit')?.disabled).toBe(true);
    http.expectNone('/api/claims/claim-1/documents');
  });

  it('uploads with a progress bar and closes with the stored document', async () => {
    const { fixture, http, close } = render();
    choose(fixture, new File(['%PDF-1.4'], 'report.pdf', { type: 'application/pdf' }));
    await fixture.whenStable();
    testId(fixture, 'upload-submit')!.click();
    await fixture.whenStable();

    const request = http.expectOne('/api/claims/claim-1/documents');
    request.event({ type: HttpEventType.UploadProgress, loaded: 50, total: 100 });
    await fixture.whenStable();
    expect(fixture.nativeElement.textContent).toContain('Uploading… 50%');

    request.flush({ documentId: 'd-1', documentName: 'report.pdf' });
    expect(close).toHaveBeenCalledWith({ documentId: 'd-1', documentName: 'report.pdf' });
  });
});

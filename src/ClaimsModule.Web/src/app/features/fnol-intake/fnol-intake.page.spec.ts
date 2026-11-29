import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideNativeDateAdapter } from '@angular/material/core';
import { provideRouter, Router } from '@angular/router';
import { closeAnimation, policy } from '../../../testing/test-data';
import { API_BASE_URL } from '../../core/api/api-config';
import { CreateClaimRequest } from '../../core/api/models';
import { errorInterceptor } from '../../core/http/error.interceptor';
import { NotificationService } from '../../core/http/notification.service';
import { FnolIntakePage } from './fnol-intake.page';

const FIRE = { code: 'COL-FIRE', name: 'Fire', perilCategory: 'Property' as const, sortOrder: 1 };
const CLAIMANT = { role: 'Claimant' as const, partyType: 'Person' as const, firstName: 'Jane', lastName: 'Doe', companyName: null, email: null, phone: null, notes: null };

describe('FnolIntakePage workflow ([S] §11.2)', () => {
  let fixture: ComponentFixture<FnolIntakePage>;
  let page: FnolIntakePage;
  let http: HttpTestingController;
  let notifications: { show: ReturnType<typeof vi.fn>; success: ReturnType<typeof vi.fn>; info: ReturnType<typeof vi.fn>; warning: ReturnType<typeof vi.fn>; error: ReturnType<typeof vi.fn> };

  beforeEach(async () => {
    notifications = { show: vi.fn(), success: vi.fn(), info: vi.fn(), warning: vi.fn(), error: vi.fn() };
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([errorInterceptor])),
        provideHttpClientTesting(),
        provideNativeDateAdapter(),
        { provide: API_BASE_URL, useValue: '/api' },
        { provide: NotificationService, useValue: notifications },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(FnolIntakePage);
    page = fixture.componentInstance;
    await fixture.whenStable();
    http.expectOne('/api/reference/cause-of-loss-codes').flush([FIRE]);
  });

  afterEach(() => document.querySelectorAll('.cdk-overlay-container').forEach((e) => (e.innerHTML = '')));

  const createButton = () => fixture.nativeElement.querySelector('[data-testid="create-claim"]') as HTMLButtonElement;
  const yesterday = () => new Date(Date.now() - 86_400_000);

  async function fillValidClaim(options: { unknownPolicy?: boolean; reserve?: number } = {}) {
    const loss = page.lossForm.controls;
    if (options.unknownPolicy) {
      loss.unknownPolicy.setValue(true);
    } else {
      loss.policy.setValue(policy());
    }
    loss.lossDay.setValue(yesterday());
    loss.causeOfLoss.setValue(FIRE);
    loss.lossDescription.setValue('Fire in the warehouse destroyed stored goods.');
    page.partiesForm.controls.parties.setValue([CLAIMANT]);
    if (options.reserve) {
      page.reserveForm.controls.enabled.setValue(true);
      page.reserveForm.controls.amount.setValue(options.reserve);
    }
    page.lossForm.markAsDirty();
    await fixture.whenStable();
  }

  function expectCreate(): TestRequest {
    return http.expectOne((r) => r.method === 'POST' && r.url === '/api/claims');
  }

  it('keeps Create Claim disabled until steps 1 and 2 are valid', async () => {
    expect(createButton().disabled).toBe(true);
    await fillValidClaim();
    expect(createButton().disabled).toBe(false);

    page.partiesForm.controls.parties.setValue([{ ...CLAIMANT, role: 'Witness' }]); // BR-C-03: a Claimant is required
    await fixture.whenStable();
    expect(createButton().disabled).toBe(true);
    expect(fixture.nativeElement.querySelector('[data-testid="claimant-warning"]')).not.toBeNull();
  });

  it('rejects a future loss date (BR-C-01)', async () => {
    page.lossForm.controls.lossDay.setValue(new Date(Date.now() + 2 * 86_400_000));
    expect(page.lossForm.controls.lossDay.hasError('future')).toBe(true);
  });

  it('submits one POST with an Idempotency-Key, reuses the key on retry, then opens the claim', async () => {
    await fillValidClaim({ reserve: 5_000 });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    createButton().click();
    const first = expectCreate();
    const body = first.request.body as CreateClaimRequest;
    expect(body.policyId).toBe('p-1');
    expect(body.causeOfLossCode).toBe('COL-FIRE');
    expect(body.parties).toEqual([CLAIMANT]);
    expect(body.initialReserve).toEqual({ component: 'Indemnity', amount: 5_000, changeReason: null });
    const key = first.request.headers.get('Idempotency-Key');
    expect(key).toBeTruthy();
    first.flush(null, { status: 500, statusText: 'Error' });
    await fixture.whenStable();
    expect(createButton().disabled).toBe(false); // values kept, can retry

    createButton().click();
    const retry = expectCreate();
    expect(retry.request.headers.get('Idempotency-Key')).toBe(key);
    retry.flush({ claimId: 'new-id', claimNumber: 'CLM-2026-0000042', status: 'Draft', validationIssues: [], reserveWarnings: [], initialReserve: null });
    await fixture.whenStable();

    expect(notifications.success).toHaveBeenCalledWith('Claim CLM-2026-0000042 created.');
    expect(navigate).toHaveBeenCalledWith(['/claims', 'new-id']);
    expect(page.hasUnsavedChanges()).toBe(false);
  });

  it('asks for confirmation when the claim will carry warnings (unknown policy, BR-C-06)', async () => {
    await fillValidClaim({ unknownPolicy: true });

    createButton().click();
    await fixture.whenStable();
    const dialog = document.querySelector('mat-dialog-container') as HTMLElement;
    expect(dialog.textContent).toContain('BR-C-06');
    http.expectNone((r) => r.method === 'POST');

    const confirm = [...dialog.querySelectorAll('button')].find((b) => b.textContent?.trim() === 'Create claim') as HTMLButtonElement;
    confirm.click();
    await closeAnimation(fixture);
    const request = expectCreate();
    expect(request.request.body.policyId).toBeNull();
    expect(request.request.body.initialReserve).toBeNull();
  });

  it('shows 422 errors inline and at the top of the step that owns them', async () => {
    await fillValidClaim();
    createButton().click();
    expectCreate().flush(
      {
        type: 'ValidationError',
        title: 'One or more validation errors occurred.',
        status: 422,
        errors: { LossDate: ['Loss date cannot be in the future.'], ClaimParties: ['At least one Claimant party is required.'] },
      },
      { status: 422, statusText: 'Unprocessable Entity' },
    );
    await fixture.whenStable();

    expect(page.lossForm.controls.lossDay.getError('server')).toBe('Loss date cannot be in the future.');
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('At least one Claimant party is required.');
    expect(page.lossForm.controls.lossDescription.value).toContain('Fire in the warehouse'); // values preserved
  });

  it('shows the live description counter and the authority indicator for the initial reserve', async () => {
    page.lossForm.controls.lossDescription.setValue('Too short');
    await fixture.whenStable();
    expect(fixture.nativeElement.querySelector('[data-testid="description-counter"]').textContent).toContain('9 / 20');

    await fillValidClaim({ reserve: 50_000 });
    // Step 3 content is rendered by the stepper; the indicator asks the API for the thresholds.
    page.reserveForm.controls.amount.setValue(50_000);
    await fixture.whenStable();
    http
      .expectOne('/api/reference/reserve-authority-thresholds')
      .flush({ autoApprovalLimit: 10_000, supervisorLimit: 100_000, managerLimit: 10_000_000, aggregateClaimLimit: 10_000_000 });
    await fixture.whenStable();
    expect(fixture.nativeElement.querySelector('[data-testid="authority-indicator"]').textContent).toContain('Supervisor or Manager approval required');
  });
});

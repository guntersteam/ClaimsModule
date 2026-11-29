import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { FormControl } from '@angular/forms';
import { API_BASE_URL } from '../core/api/api-config';
import { ApiError } from '../core/api/api-error';
import { AuthorityIndicatorComponent } from './components/authority-indicator.component';
import { StatusBadgeComponent } from './components/badge.component';
import { applyServerErrors, minTrimmedLength, toDateOnly } from './forms';
import { auditTone, humanize } from './labels';
import { FileSizePipe } from './pipes/file-size.pipe';

describe('labels and pipes', () => {
  it('humanizes enum values but keeps acronyms', () => {
    expect(humanize('UnderInvestigation')).toBe('Under investigation');
    expect(humanize('SubrogationRecoverable')).toBe('Subrogation recoverable');
    expect(humanize('ALAE')).toBe('ALAE');
    expect(humanize(null)).toBe('');
  });

  it('formats file sizes', () => {
    const pipe = new FileSizePipe();
    expect([pipe.transform(512), pipe.transform(2048), pipe.transform(5 * 1024 * 1024)]).toEqual(['512 B', '2.0 KB', '5.0 MB']);
  });

  it('highlights failures and breaches in the audit log', () => {
    expect(auditTone('GL_POSTING_FAILED')).toBe('danger');
    expect(auditTone('SLA_BREACH_DETECTED')).toBe('danger');
    expect(auditTone('RESERVE_APPROVED')).toBe('success');
    expect(auditTone('PARTY_ADDED')).toBe('info');
  });
});

describe('form helpers', () => {
  it('maps API field errors onto controls case-insensitively and returns the rest', () => {
    const lossDate = new FormControl('x');
    const error = new ApiError(422, { errors: { LossDate: ['Loss date cannot be in the future.'], ClaimParties: ['At least one Claimant is required.'] } }, '');

    const unmatched = applyServerErrors(error, { lossdate: lossDate });

    expect(lossDate.getError('server')).toBe('Loss date cannot be in the future.');
    expect(unmatched).toEqual(['At least one Claimant is required.']);
  });

  it('validates trimmed lengths and formats calendar dates', () => {
    expect(minTrimmedLength(20)(new FormControl('   too short      '))).toEqual({ minTrimmedLength: { requiredLength: 20, actualLength: 9 } });
    expect(minTrimmedLength(20)(new FormControl('This one is long enough'))).toBeNull();
    expect(toDateOnly(new Date(2026, 0, 5))).toBe('2026-01-05');
  });
});

describe('StatusBadgeComponent', () => {
  it.each([
    ['Draft', 'Draft', 'var(--claim-status-draft)'],
    ['UnderInvestigation', 'Under investigation', 'var(--claim-status-underinvestigation)'],
    ['Reopened', 'Reopened', 'var(--claim-status-reopened)'],
  ] as const)('renders %s with its [S] §11.1 colour', async (status, label, colour) => {
    const fixture = TestBed.createComponent(StatusBadgeComponent);
    fixture.componentRef.setInput('status', status);
    await fixture.whenStable();
    const span = fixture.nativeElement.querySelector('span') as HTMLElement;
    expect(span.textContent?.trim()).toBe(label);
    expect(span.getAttribute('style')).toContain(colour);
  });
});

describe('AuthorityIndicatorComponent', () => {
  async function render(delta: number | null, netTotal = 0, override = false) {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), { provide: API_BASE_URL, useValue: '/api' }],
    });
    const fixture = TestBed.createComponent(AuthorityIndicatorComponent);
    fixture.componentRef.setInput('delta', delta);
    fixture.componentRef.setInput('claimNetTotal', netTotal);
    fixture.componentRef.setInput('hasLimitOverride', override);
    TestBed.inject(HttpTestingController)
      .expectOne('/api/reference/reserve-authority-thresholds')
      .flush({ autoApprovalLimit: 10_000, supervisorLimit: 100_000, managerLimit: 10_000_000, aggregateClaimLimit: 10_000_000 });
    await fixture.whenStable();
    return (fixture.nativeElement as HTMLElement).textContent?.replace(/\s+/g, ' ').trim();
  }

  it('shows the tier for the amount using the thresholds from the API ([S] §6.3)', async () => {
    expect(await render(10_000)).toBe('✓ Auto-approved (≤ $10,000)');
  });

  it('uses |delta| for decreases (Q-10)', async () => {
    expect(await render(-50_000)).toBe('⚠ Supervisor or Manager approval required');
  });

  it('flags Manager authority above $100,000', async () => {
    expect(await render(150_000)).toBe('⚠ Manager approval required');
  });

  it('warns about the aggregate claim limit unless overridden (BR-R-05)', async () => {
    expect(await render(5_000, 9_999_000)).toContain('Exceeds the $10,000,000 aggregate claim limit');
  });

  it('shows nothing for no amount', async () => {
    expect(await render(null)).toBe('');
  });
});

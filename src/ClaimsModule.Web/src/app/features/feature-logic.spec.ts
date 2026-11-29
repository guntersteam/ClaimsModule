import { convertToParamMap } from '@angular/router';
import { claim, policy, reserves, transaction } from '../../testing/test-data';
import { closureChecklist, documentProblem, openChecklist, requiresReason, reserveDelta, withdrawChecklist } from './claim-detail/claim-detail.logic';
import { relatedTab } from './claim-detail/tabs/audit-tab.component';
import { EMPTY_FILTER, isFiltered, parseFilter, toApiQuery, toQueryParams } from './claims-list/claims-filter';
import { buildCreateClaimRequest, combineLossDate, inForceState, predictedWarnings, stepOfErrorKey } from './fnol-intake/fnol-model';

describe('claims list filter (URL state)', () => {
  it('parses query params, ignoring invalid values', () => {
    const filter = parseFilter(
      convertToParamMap({ status: ['Open', 'Bogus', 'Closed'], dateFrom: '2026-11-01', dateTo: 'nope', mine: 'true', page: '3', pageSize: '7' }),
    );
    expect(filter.statuses).toEqual(['Open', 'Closed']);
    expect(filter.dateFrom).toBe('2026-11-01');
    expect(filter.dateTo).toBeNull();
    expect(filter.assignedToMe).toBe(true);
    expect(filter.page).toBe(3);
    expect(filter.pageSize).toBe(20); // 7 is not an allowed page size
  });

  it('round-trips through query params and omits defaults', () => {
    expect(toQueryParams(EMPTY_FILTER)).toEqual({
      status: null, dateFrom: null, dateTo: null, handler: null, mine: null, cause: null, search: null, page: null, pageSize: null,
    });
    const filter = { ...EMPTY_FILTER, statuses: ['Draft' as const], handlerId: 'u1', page: 2, pageSize: 50 };
    expect(parseFilter(convertToParamMap(toQueryParams(filter)))).toEqual(filter);
  });

  it('builds the API query: "Assigned to me" uses the signed-in user, dates cover whole days', () => {
    const query = toApiQuery({ ...EMPTY_FILTER, assignedToMe: true, handlerId: 'other', dateFrom: '2026-11-01', dateTo: '2026-11-02' }, 'me');
    expect(query.assignedHandlerId).toBe('me');
    expect(new Date(query.dateFrom!).getHours()).toBe(0);
    const to = new Date(query.dateTo!);
    expect([to.getDate(), to.getHours(), to.getMinutes()]).toEqual([2, 23, 59]);
    expect(isFiltered(EMPTY_FILTER)).toBe(false);
    expect(isFiltered({ ...EMPTY_FILTER, search: 'CLM' })).toBe(true);
  });
});

describe('FNOL model', () => {
  const values = {
    policy: policy(),
    unknownPolicy: false,
    lossDate: new Date('2026-11-24T10:00:00Z'),
    causeOfLoss: { code: 'COL-FIRE', name: 'Fire', perilCategory: 'Property' as const, sortOrder: 1 },
    lossDescription: '  Fire in the warehouse destroyed stored goods.  ',
    lossLocation: ' ',
    estimatedLossAmount: null,
    parties: [],
    riskObjects: [],
    reserve: { component: 'Indemnity' as const, amount: 5_000, changeReason: '' },
  };

  it('builds the single POST /api/claims body', () => {
    const request = buildCreateClaimRequest(values);
    expect(request.policyId).toBe('p-1');
    expect(request.lossDate).toBe('2026-11-24T10:00:00.000Z');
    expect(request.lossDescription).toBe('Fire in the warehouse destroyed stored goods.');
    expect(request.lossLocation).toBeNull();
    expect(request.causeOfLossCode).toBe('COL-FIRE');
    expect(request.initialReserve).toEqual({ component: 'Indemnity', amount: 5_000, changeReason: null });
  });

  it('drops the policy and the initial reserve for an unknown policy (Q-17)', () => {
    const request = buildCreateClaimRequest({ ...values, unknownPolicy: true });
    expect(request.policyId).toBeNull();
    expect(request.initialReserve).toBeNull();
  });

  it('computes the in-force badge from the period and status', () => {
    expect(inForceState(policy(), new Date(2026, 5, 1))).toBe('in-force');
    expect(inForceState(policy(), new Date(2027, 0, 2))).toBe('outside');
    expect(inForceState(policy({ status: 'Expired' }), new Date(2026, 5, 1))).toBe('expired');
  });

  it('predicts the warnings the API will record (BR-C-06, BR-C-02)', () => {
    expect(predictedWarnings(null, true, new Date())[0]).toContain('BR-C-06');
    expect(predictedWarnings(policy({ expirationDate: '2023-12-31' }), false, new Date(2026, 0, 1))[0]).toContain('BR-C-02');
    expect(predictedWarnings(policy(), false, new Date(2026, 0, 1))).toEqual([]);
  });

  it('combines the date and the optional time', () => {
    expect(combineLossDate(new Date(2026, 10, 24, 18, 0), null)?.getHours()).toBe(0);
    const combined = combineLossDate(new Date(2026, 10, 24), new Date(2000, 0, 1, 14, 30));
    expect([combined?.getDate(), combined?.getHours(), combined?.getMinutes()]).toEqual([24, 14, 30]);
    expect(combineLossDate(null, new Date())).toBeNull();
  });

  it('routes API error keys to the stepper step that owns them', () => {
    expect(['LossDate', 'PolicyId', 'CauseOfLossCode'].map(stepOfErrorKey)).toEqual([0, 0, 0]);
    expect(['ClaimParties', 'Parties[0].Email', 'RiskObjects[1].AssetDescription'].map(stepOfErrorKey)).toEqual([1, 1, 1]);
    expect(['InitialReserve', 'InitialReserve.Amount'].map(stepOfErrorKey)).toEqual([2, 2]);
  });
});

describe('claim detail rules (display-only)', () => {
  it('derives the CC-01..04 closure checklist', () => {
    const pending = closureChecklist(claim(), reserves([transaction()], 0));
    expect(pending.find((i) => i.code === 'CC-01')?.ok).toBe(false);

    const openBalance = closureChecklist(claim(), reserves([transaction({ approvalStatus: 'Approved' })], 5_000));
    expect(openBalance.map((i) => [i.code, i.ok, i.blocking])).toEqual([
      ['CC-01', true, true],
      ['CC-02', true, true],
      ['CC-03', true, true],
      ['CC-04', false, false],
    ]);

    const noClaimant = closureChecklist(claim({ parties: [] }), reserves());
    expect(noClaimant.find((i) => i.code === 'CC-03')?.ok).toBe(false);
  });

  it('blocks Draft → Open until BR-C-02 is acknowledged', () => {
    const issue = { issueId: 'i1', ruleCode: 'BR-C-02', severity: 'Warning' as const, field: 'LossDate', message: 'Outside', isAcknowledged: false, acknowledgedAt: null, acknowledgedByUserId: null };
    expect(openChecklist(claim({ status: 'Draft', validationIssues: [issue] })).find((i) => i.code === 'BR-C-02')?.ok).toBe(false);
    expect(openChecklist(claim({ status: 'Draft', validationIssues: [{ ...issue, isAcknowledged: true }] })).every((i) => i.ok)).toBe(true);
  });

  it('requires reasons for close, withdraw and reopen only (Q-07) and blocks withdrawal while approvals are pending (Q-29)', () => {
    expect((['Closed', 'Withdrawn', 'Reopened', 'Open', 'PendingPayment'] as const).map(requiresReason)).toEqual([true, true, true, false, false]);
    expect(withdrawChecklist(reserves([transaction()]))[0].ok).toBe(false);
  });

  it('computes the reserve delta for Add / Adjust / Reverse (Q-09, R-03)', () => {
    expect(reserveDelta('Indemnity', 'Add', 5_000, 10_000)).toBe(5_000);
    expect(reserveDelta('Indemnity', 'Adjust', 2_000, 10_000)).toBe(-8_000);
    expect(reserveDelta('Indemnity', 'Reverse', null, 10_000)).toBe(-10_000);
    expect(reserveDelta('SubrogationRecoverable', 'Add', 3_000, 0)).toBe(-3_000);
    expect(reserveDelta('SubrogationRecoverable', 'Adjust', 8_000, -2_000)).toBe(-6_000);
    expect(reserveDelta('Indemnity', 'Add', null, 0)).toBeNull();
  });

  it('pre-checks uploads against the MIME allowlist and 50 MB', () => {
    expect(documentProblem(new File(['x'], 'a.pdf', { type: 'application/pdf' }))).toBeNull();
    expect(documentProblem(new File(['x'], 'setup.exe', { type: 'application/x-msdownload' }))).toContain('File type is not allowed');
    expect(documentProblem(new File([], 'empty.txt', { type: 'text/plain' }))).toBe('The file is empty.');
  });

  it('links audit entries to the tab that shows the related entity', () => {
    const entry = { relatedEntityType: 'ReserveTransaction' } as Parameters<typeof relatedTab>[0];
    expect(relatedTab(entry)).toBe('reserves');
    expect(relatedTab({ ...entry, relatedEntityType: 'ClaimDocument' })).toBe('documents');
    expect(relatedTab({ ...entry, relatedEntityType: 'Policy' })).toBeNull();
  });
});

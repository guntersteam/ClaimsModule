import { computed, signal } from '@angular/core';
import { ComponentFixture } from '@angular/core/testing';
import {
  ClaimDetail,
  ClaimReserves,
  DirectoryUser,
  MockUser,
  Policy,
  ReserveTransaction,
  UserRole,
} from '../app/core/api/api.models';
import { SessionStore } from '../app/core/auth/session.store';
import { UserDirectory } from '../app/core/auth/user-directory.service';

export const ORG = '5f0c8a3e-0d7b-4a43-9a52-1c3f7e2b9d10';

export const USERS: Record<'handler' | 'otherHandler' | 'supervisor' | 'manager', MockUser> = {
  handler: { username: 'hannah.handler', userId: 'u-handler', displayName: 'Hannah Handler', role: 'Handler', organisationId: ORG },
  otherHandler: { username: 'henry.handler', userId: 'u-henry', displayName: 'Henry Handler', role: 'Handler', organisationId: ORG },
  supervisor: { username: 'sam.supervisor', userId: 'u-supervisor', displayName: 'Sam Supervisor', role: 'Supervisor', organisationId: ORG },
  manager: { username: 'mia.manager', userId: 'u-manager', displayName: 'Mia Manager', role: 'Manager', organisationId: ORG },
};

/** A SessionStore stand-in whose user can be switched in a test. */
export function sessionStub(user: MockUser | null = USERS.handler) {
  const current = signal<MockUser | null>(user);
  return {
    current,
    provider: {
      provide: SessionStore,
      useValue: {
        user: current.asReadonly(),
        isAuthenticated: computed(() => current() !== null),
        token: () => (current() ? 'test-token' : null),
        hasExpiredSession: () => false,
        login: () => {
          throw new Error('not used');
        },
        logout: () => current.set(null),
      } satisfies Partial<SessionStore>,
    },
  };
}

export const userDirectoryStub = {
  provide: UserDirectory,
  useValue: {
    all: signal<DirectoryUser[]>(Object.values(USERS).map((u) => ({ userId: u.userId, displayName: u.displayName, role: u.role }))),
    load: () => undefined,
    reset: () => undefined,
    nameOf: (id: string | null | undefined) => Object.values(USERS).find((u) => u.userId === id)?.displayName ?? (id ? 'Unknown user' : 'System'),
  } satisfies Partial<UserDirectory>,
};

export function policy(overrides: Partial<Policy> = {}): Policy {
  return {
    policyId: 'p-1',
    policyNumber: 'POL-2024-001001',
    clientName: 'Meridian Transport LLC',
    effectiveDate: '2024-01-01',
    expirationDate: '2026-12-31',
    status: 'Active',
    coverageTypes: [],
    ...overrides,
  };
}

export function transaction(overrides: Partial<ReserveTransaction> = {}): ReserveTransaction {
  return {
    reserveTransactionId: 't-1',
    reserveComponentId: 'c-1',
    component: 'Indemnity',
    changeSequence: 1,
    transactionType: 'Add',
    amount: 50_000,
    previousBalance: null,
    newBalance: null,
    requiredAuthority: 'Supervisor',
    approvalStatus: 'PendingApproval',
    changeReason: 'Initial estimate',
    submittedByUserId: USERS.handler.userId,
    submittedAt: '2026-11-26T10:00:00Z',
    approvedByUserId: null,
    approvedAt: null,
    rejectedByUserId: null,
    rejectedAt: null,
    rejectionReason: null,
    postingStatus: 'Pending',
    postingJobId: null,
    ...overrides,
  };
}

export function reserves(transactions: ReserveTransaction[] = [], balance = 0): ClaimReserves {
  const pending = transactions.filter((t) => t.approvalStatus === 'PendingApproval').reduce((sum, t) => sum + t.amount, 0);
  return {
    components: transactions.length
      ? [{ reserveComponentId: 'c-1', component: 'Indemnity', status: 'Active', currentBalance: balance, pendingAmount: pending }]
      : [],
    transactions,
    netTotal: balance,
  };
}

export function claim(overrides: Partial<ClaimDetail> = {}): ClaimDetail {
  return {
    claimId: 'claim-1',
    claimNumber: 'CLM-2026-0000001',
    status: 'Open',
    validNextStatuses: ['UnderInvestigation', 'PendingPayment', 'Closed', 'Withdrawn'],
    severity: null,
    reportedDate: '2026-11-25T10:00:00Z',
    policyId: 'p-1',
    policyNumber: 'POL-2024-001001',
    clientName: 'Meridian Transport LLC',
    assignedHandlerId: USERS.handler.userId,
    assignedHandlerName: 'Hannah Handler',
    reserveLimitOverride: false,
    closedAt: null,
    closureReason: null,
    notes: null,
    isSlaBreached: false,
    lossEvent: {
      lossDate: '2026-11-24T10:00:00Z',
      lossDescription: 'Fire in the warehouse destroyed stored goods.',
      lossLocation: 'Main street 1',
      causeOfLossCode: 'COL-FIRE',
      causeOfLossName: 'Fire',
      estimatedLossAmount: 25_000,
      reportDate: '2026-11-25T10:00:00Z',
      policeReportNumber: null,
    },
    parties: [
      {
        partyId: 'party-1',
        role: 'Claimant',
        partyType: 'Person',
        firstName: 'Jane',
        lastName: 'Doe',
        companyName: null,
        displayName: 'Jane Doe',
        email: 'jane@example.com',
        phone: null,
        notes: null,
        isActive: true,
      },
    ],
    riskObjects: [],
    validationIssues: [],
    reserves: [],
    documents: [],
    recentAuditEntries: [],
    ...overrides,
  };
}

export function userWithRole(role: UserRole): MockUser {
  return role === 'Handler' ? USERS.handler : role === 'Supervisor' ? USERS.supervisor : USERS.manager;
}

/** Dialogs emit afterClosed() once their close animation has finished. */
export async function closeAnimation(fixture: ComponentFixture<unknown>): Promise<void> {
  await new Promise((resolve) => setTimeout(resolve, 400));
  await fixture.whenStable();
}

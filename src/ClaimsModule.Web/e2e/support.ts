import { expect, Page } from '@playwright/test';

/** Seeded mock users (API appsettings Auth:MockUsers). */
export const USERS = {
  handler: { username: 'hannah.handler', name: 'Hannah Handler', role: 'Handler' },
  supervisor: { username: 'sam.supervisor', name: 'Sam Supervisor', role: 'Supervisor' },
  manager: { username: 'mia.manager', name: 'Mia Manager', role: 'Manager' },
} as const;
type User = (typeof USERS)[keyof typeof USERS];

/** Seeded policies ([S] §5.5). */
export const POLICIES = {
  active: { search: 'Meridian', number: 'POL-2024-001001' },
  expired: { search: 'POL-2023-000099', number: 'POL-2023-000099' },
} as const;

export async function signIn(page: Page, user: User): Promise<void> {
  await page.goto('/login');
  await page.getByTestId(`login-${user.username}`).click();
  await expect(page.getByTestId('current-user')).toHaveText(user.name);
}

/** Role switcher in the header ([S] §11.4). */
export async function switchUser(page: Page, user: User): Promise<void> {
  await page.getByTestId('user-menu').click();
  await page.getByTestId(`switch-${user.username}`).click();
  await expect(page.getByTestId('current-user')).toHaveText(user.name);
  await expect(page.getByTestId('current-role')).toHaveText(user.role);
}

function usDate(date: Date): string {
  return `${date.getMonth() + 1}/${date.getDate()}/${date.getFullYear()}`;
}

export interface CreatedClaim {
  claimNumber: string;
  url: string;
}

/** Walks the three FNOL steps ([S] §11.2) and returns the created claim. */
export async function createClaim(
  page: Page,
  options: { policy: (typeof POLICIES)[keyof typeof POLICIES]; description: string; expectWarnings?: boolean },
): Promise<CreatedClaim> {
  await page.goto('/claims/new');

  // Step 1 — policy & loss details
  await page.getByPlaceholder('Policy number or client name').fill(options.policy.search);
  await page.getByRole('option', { name: new RegExp(options.policy.number) }).click();
  await expect(page.getByTestId('selected-policy')).toContainText(options.policy.number);
  await page.getByTestId('loss-date').fill(usDate(new Date(Date.now() - 86_400_000)));
  await page.getByTestId('loss-date').blur();
  await page.getByTestId('cause-of-loss').fill('Fire');
  await page.getByRole('option', { name: /^Fire/ }).click();
  await page.getByTestId('loss-description').fill(options.description);
  await page.getByTestId('step1-next').click();

  // Step 2 — parties & risk objects
  await page.getByLabel('First name').fill('Jane');
  await page.getByLabel('Last name').fill('Doe');
  await page.getByRole('button', { name: 'Add party' }).click();
  await expect(page.getByTestId('claimant-warning')).toHaveCount(0);
  await page.getByLabel('Asset description').fill('Warehouse stock');
  await page.getByRole('button', { name: 'Add risk object' }).click();
  await page.getByTestId('step2-next').click();

  // Step 3 — review & create
  await page.getByTestId('create-claim').click();
  if (options.expectWarnings) {
    const dialog = page.getByRole('dialog');
    await expect(dialog).toContainText('Create claim with warnings?');
    await dialog.getByRole('button', { name: 'Create claim' }).click();
  }

  await expect(page).toHaveURL(/\/claims\/[0-9a-f-]{36}/);
  const claimNumber = (await page.getByTestId('claim-number').textContent())!.trim();
  expect(claimNumber).toMatch(/^CLM-\d{4}-\d{7}$/);
  return { claimNumber, url: page.url() };
}

export async function openTab(page: Page, name: 'Overview' | 'Parties' | 'Reserves' | 'Documents' | 'Audit log'): Promise<void> {
  await page.getByRole('tab', { name }).click();
}

export async function changeStatus(page: Page, target: string): Promise<void> {
  await page.getByTestId('change-status').click();
  await page.getByTestId(`transition-${target}`).click();
}

/** Adds a reserve through the slide-in panel and returns the new transaction id. */
export async function addReserve(page: Page, amount: number, reason: string): Promise<string> {
  await openTab(page, 'Reserves');
  const before = await page.locator('[data-testid^="reserve-row-"]').count();
  await page.getByTestId('add-reserve').click();
  await page.getByTestId('reserve-panel-amount').fill(String(amount));
  await page.getByTestId('reserve-panel-reason').fill(reason);
  await page.getByTestId('reserve-panel-submit').click();
  await expect(page.locator('[data-testid^="reserve-row-"]')).toHaveCount(before + 1);
  const ids = await page.locator('[data-testid^="reserve-row-"]').evaluateAll((rows) => rows.map((r) => r.getAttribute('data-testid')!.replace('reserve-row-', '')));
  return ids[0]; // newest first
}

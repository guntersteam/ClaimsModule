import { expect, test } from '@playwright/test';
import { addReserve, changeStatus, createClaim, openTab, POLICIES, signIn, switchUser, USERS } from './support';

// Decision F-3 scenarios, against the real API and database.

test('sign in shows the user and role; the role switcher changes the signed-in user', async ({ page }) => {
  await signIn(page, USERS.handler);
  await expect(page.getByTestId('current-role')).toHaveText('Handler');
  await expect(page.getByRole('heading', { name: 'Claims' })).toBeVisible();

  await switchUser(page, USERS.manager);
  await page.getByTestId('user-menu').click();
  await page.getByTestId('sign-out').click();
  await expect(page).toHaveURL(/\/login/);
});

test('FNOL creates a draft claim that appears in the list and can be opened (Draft → Open, auto-assign)', async ({ page }) => {
  await signIn(page, USERS.handler);
  const created = await createClaim(page, { policy: POLICIES.active, description: 'E2E: fire in the warehouse destroyed stored goods.' });

  await expect(page.getByTestId('claim-status')).toHaveText('Draft');
  await expect(page.getByTestId('header-policy')).toContainText(POLICIES.active.number);

  await changeStatus(page, 'Open');
  await page.getByTestId('confirm-transition').click();
  await expect(page.getByTestId('claim-status')).toHaveText('Open');
  await expect(page.getByTestId('assigned-handler')).toHaveText(USERS.handler.name);

  await page.goto('/claims');
  await page.getByTestId('filter-search').fill(created.claimNumber);
  await expect(page.getByTestId(`claim-row-${created.claimNumber}`)).toBeVisible();
  await expect(page.getByTestId('claims-count')).toHaveText('1 claim');
  await page.getByTestId(`claim-row-${created.claimNumber}`).click();
  await expect(page.getByTestId('claim-number')).toHaveText(created.claimNumber);
});

test('BR-C-02: FNOL on the expired policy needs the warning acknowledged before Draft → Open', async ({ page }) => {
  await signIn(page, USERS.handler);
  await createClaim(page, { policy: POLICIES.expired, description: 'E2E: loss reported against an expired policy period.', expectWarnings: true });

  await expect(page.getByTestId('issue-BR-C-02')).toBeVisible();
  await changeStatus(page, 'Open');
  await expect(page.getByTestId('ack-required')).toBeVisible();
  await expect(page.getByTestId('confirm-transition')).toBeDisabled();

  await page.getByTestId('ack-in-dialog').click();
  await expect(page.getByTestId('confirm-transition')).toBeEnabled();
  await page.getByTestId('confirm-transition').click();
  await expect(page.getByTestId('claim-status')).toHaveText('Open');

  await openTab(page, 'Audit log');
  await expect(page.getByTestId('audit-VALIDATION_ISSUE_ACKNOWLEDGED').first()).toBeVisible();
});

test('reserve > $10k: no self-approval; approved by a supervisor; GL posting reaches Posted', async ({ page }) => {
  await signIn(page, USERS.handler);
  await createClaim(page, { policy: POLICIES.active, description: 'E2E: reserve approval and GL posting workflow.' });

  const transactionId = await addReserve(page, 25_000, 'Initial indemnity estimate');
  await expect(page.getByTestId(`approval-${transactionId}`)).toHaveText('Pending approval');
  // The submitter (a handler) can retract but never sees Approve/Reject.
  await expect(page.getByTestId(`retract-${transactionId}`)).toBeVisible();
  await expect(page.getByTestId(`approve-${transactionId}`)).toHaveCount(0);

  // Self-approval check with a supervisor as the submitter.
  await switchUser(page, USERS.supervisor);
  const ownTransaction = await addReserve(page, 30_000, 'Supervisor expense estimate');
  await expect(page.getByTestId(`approve-${ownTransaction}`)).toHaveCount(0);
  await expect(page.getByTestId(`retract-${ownTransaction}`)).toBeVisible();

  // The supervisor approves the handler's transaction.
  await expect(page.getByTestId(`approve-${transactionId}`)).toBeEnabled();
  await page.getByTestId(`approve-${transactionId}`).click();
  await page.getByRole('dialog').getByRole('button', { name: 'Approve' }).click();
  await expect(page.getByTestId(`approval-${transactionId}`)).toHaveText('Approved');

  // The Hangfire job posts asynchronously; the tab re-checks while the posting is pending. Polled, no fixed sleep.
  await expect(page.getByTestId(`posting-${transactionId}`)).toHaveText('Posted', { timeout: 90_000 });

  await openTab(page, 'Audit log');
  for (const event of ['RESERVE_CREATED', 'RESERVE_APPROVED', 'GL_POSTING_SIMULATED']) {
    await expect(page.getByTestId(`audit-${event}`).first()).toBeVisible();
  }
});

test('documents: upload with the allowlist, list, and download through the issued URL', async ({ page }) => {
  await signIn(page, USERS.handler);
  await createClaim(page, { policy: POLICIES.active, description: 'E2E: document upload and download workflow.' });
  await openTab(page, 'Documents');

  const content = `E2E police report ${Date.now()}`;
  await page.getByTestId('upload-document').click();
  await page.getByTestId('document-file').setInputFiles({ name: 'police-report.txt', mimeType: 'text/plain', buffer: Buffer.from(content) });
  await page.getByTestId('document-type').click();
  await page.getByRole('option', { name: 'Police report' }).click();
  await page.getByTestId('upload-submit').click();

  const row = page.getByRole('row', { name: /police-report\.txt/ });
  await expect(row).toBeVisible();
  await expect(row).toContainText('Hannah Handler');

  // The new tab navigates to the API-issued read URL (signed local URL or SAS). The response is an attachment, so the
  // browser turns the tab into a download; capture the URL from the navigation and check the bytes it serves.
  const navigation = page
    .context()
    .waitForEvent('request', (request) => request.isNavigationRequest() && /\/api\/files\/local\?|sig=/.test(request.url()));
  await row.getByRole('button', { name: /Download/ }).click();
  const readUrl = (await navigation).url();
  expect(readUrl).toMatch(/\/api\/files\/local\?|sig=/);
  const download = await page.request.get(readUrl);
  expect(download.ok()).toBe(true);
  expect(await download.text()).toBe(content);

  await openTab(page, 'Audit log');
  await expect(page.getByTestId('audit-DOCUMENT_UPLOADED').first()).toBeVisible();
  await expect(page.getByTestId('audit-CLAIM_CREATED').first()).toBeVisible();
});

test('an expired or missing session is sent to sign in', async ({ page }) => {
  await page.goto('/claims');
  await expect(page).toHaveURL(/\/login\?returnUrl=%2Fclaims/);
});

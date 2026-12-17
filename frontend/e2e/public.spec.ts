import { expect, test } from '@playwright/test';

test.describe('Public newspaper', () => {
  test('homepage shows masthead, top bar, navigation, lead story and ads', async ({ page }) => {
    await page.goto('/');
    await expect(page.locator('.np-topbar')).toContainText('Riverside & San Bernardino Counties');
    await expect(page.locator('.np-topbar')).toContainText('FREE ONLINE EDITION');
    await expect(page.locator('.np-title')).toContainText('IE Happy News');
    await expect(page.getByText('No Bad News. No Politics. No Paywalls.').first()).toBeVisible();
    await expect(page.getByText('Bringing Good News to the Inland Empire').first()).toBeVisible();
    const nav = page.getByRole('navigation', { name: 'Sections' });
    for (const label of ["Today's Edition", 'Riverside County', 'San Bernardino County', 'Community', 'Heartwarming', 'Humor', 'Back Issues', 'About Us']) {
      await expect(nav.getByRole('link', { name: label, exact: true })).toBeAttached();
    }
    await expect(nav.getByRole('link', { name: /Submit a Happy News Story/i })).toBeAttached();
    const lead = page.locator('.story--ExtraLarge').first();
    await expect(lead).toBeVisible();
    await expect(page.locator('.ad').first()).toBeVisible();
    expect(await page.locator('.ad').count()).toBeGreaterThanOrEqual(6);
    await expect(page.locator('.np-footer')).toContainText(/KMEN129/i);
  });

  test('story headlines go through the tracking redirect and open in a new tab safely', async ({ page }) => {
    await page.goto('/');
    const link = page.locator('.story a[href^="/api/redirect/story/"]').first();
    await expect(link).toHaveAttribute('target', '_blank');
    await expect(link).toHaveAttribute('rel', /noopener/);
  });

  test('redirect endpoint only goes to stored destinations', async ({ request }) => {
    const ok = await request.get('/api/redirect/story/1', { maxRedirects: 0 });
    expect(ok.status()).toBe(302);
    expect(ok.headers()['location']).toMatch(/^https:\/\/example\.com\/demo\//);
    const missing = await request.get('/api/redirect/story/999999', { maxRedirects: 0 });
    expect(missing.headers()['location']).toBe('/');
    const injected = await request.get('/api/redirect/story/1?url=https://evil.example', { maxRedirects: 0 });
    expect(injected.headers()['location']).not.toContain('evil');
  });

  test('county and category sections render stories', async ({ page }) => {
    await page.goto('/section/riverside-county');
    await expect(page.locator('.np-page-title')).toContainText(/Riverside/i);
    await expect(page.locator('.story').first()).toBeVisible();
    await page.goto('/category/humor');
    await expect(page.locator('.np-page-title')).toContainText(/Humor/i);
  });

  test('back issues lists archived stories with filters', async ({ page }) => {
    await page.goto('/back-issues');
    await expect(page.locator('.np-page-title')).toContainText(/Back Issues/i);
    await expect(page.locator('.story').first()).toBeVisible();
    await page.getByLabel('Search headlines').fill('zzzz-no-such-story');
    await page.getByRole('button', { name: 'Search', exact: true }).click();
    await expect(page.getByText(/No back issues match/)).toBeVisible();
  });

  test('reader can submit a happy news story', async ({ page }) => {
    await page.goto('/submit-story');
    await page.getByLabel(/Link to the original news article/i).fill(`https://example.org/e2e-good-news-${Date.now()}`);
    await page.getByLabel(/Suggested headline/i).fill('E2E test: neighbors paint a mural');
    await page.waitForTimeout(3500); // the form token is only accepted after a few seconds (bot protection)
    await page.getByRole('button', { name: /Send to the Editor/i }).click();
    await expect(page.getByText('Thank you for sharing some good news! Our editor will review your submission before publication.')).toBeVisible();
  });

  test('submission form rejects non-web links', async ({ page }) => {
    await page.goto('/submit-story');
    await page.getByLabel(/Link to the original news article/i).fill('javascript:alert(1)');
    await page.waitForTimeout(3500);
    await page.getByRole('button', { name: /Send to the Editor/i }).click();
    await expect(page.getByText(/Thank you for sharing/)).toHaveCount(0);
  });

  test('unknown pages return 404', async ({ page }) => {
    const r = await page.goto('/this-page-does-not-exist');
    expect(r?.status()).toBe(404);
  });

  test('admin API rejects anonymous visitors', async ({ request }) => {
    const r = await request.get('/api/admin/dashboard');
    expect([401, 403]).toContain(r.status());
  });
});

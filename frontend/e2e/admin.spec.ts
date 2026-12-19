import { expect, test } from '@playwright/test';

test.use({ storageState: 'e2e/.auth/admin.json' });

test.describe('Wire Room', () => {
  test('login page rejects a wrong password with a generic message', async ({ browser }) => {
    const ctx = await browser.newContext({ storageState: { cookies: [], origins: [] } });
    const page = await ctx.newPage();
    await page.goto('/wire-room/login');
    await page.getByLabel('Email').fill('nobody@example.com');
    await page.getByLabel('Password').fill('Wrong-password-123');
    await page.getByRole('button', { name: 'Sign In' }).click();
    await expect(page.getByRole('alert')).toContainText(/incorrect|invalid/i);
    await ctx.close();
  });

  test('dashboard shows statistics and quick actions', async ({ page }) => {
    await page.goto('/wire-room');
    await expect(page.getByText('Published stories')).toBeVisible();
    for (const action of ['+ Add News Story', '+ Add Advertisement', 'Manage Homepage', 'View Analytics']) {
      await expect(page.getByRole('link', { name: action })).toBeVisible();
    }
  });

  test('duplicate article URLs are blocked', async ({ page }) => {
    await page.goto('/wire-room/stories/new');
    await page.getByLabel('Original article URL *').fill('https://www.example.com/demo/local-bakery-gives-away-500-free-meals/?utm_source=test');
    await page.getByLabel('Headline *').click();
    await expect(page.getByText(/This article has already been published on/)).toBeVisible();
  });

  test('editor can create, archive, restore and delete a story', async ({ page }) => {
    const headline = `E2E Story ${Date.now()}`;
    await page.goto('/wire-room/stories/new');
    await page.getByLabel('Original article URL *').fill(`https://example.org/e2e/${Date.now()}`);
    await page.getByLabel('Headline *').fill(headline);
    await page.getByLabel('News source *').fill('E2E Gazette');
    await page.getByRole('button', { name: /Publish Story/ }).click();
    await expect(page).toHaveURL(/\/wire-room\/stories$/);

    await page.getByLabel('Search stories').fill(headline);
    await page.getByRole('button', { name: 'Search' }).click();
    const row = page.locator('tr', { hasText: headline });
    await expect(row).toContainText('Published');

    // It appears on the public site.
    const pub = await page.request.get('/api/public/feed?page=1');
    expect(await pub.text()).toContain(headline);

    await row.getByRole('button', { name: 'Archive' }).click();
    await expect(row).toContainText('Archived');
    await row.getByRole('button', { name: 'Restore' }).click();
    await expect(row).toContainText('Published');
    page.once('dialog', d => d.accept());
    await row.getByRole('button', { name: 'Delete' }).click();
    await expect(page.locator('tr', { hasText: headline })).toHaveCount(0);
  });

  test('advertisements list shows the vintage ads with statistics', async ({ page }) => {
    await page.goto('/wire-room/advertisements');
    await expect(page.getByText('Click-through').first()).toBeVisible();
    expect(await page.locator('.ad').count()).toBeGreaterThanOrEqual(6);
  });

  test('layout designer loads the draft and saves changes', async ({ page }) => {
    await page.goto('/wire-room/layout');
    await expect(page.locator('.ld-section').first()).toBeVisible();
    const before = await page.locator('.ld-section').count();
    await page.getByRole('button', { name: '+ Three columns (1 + 1 + 1)' }).click();
    await expect(page.getByText('Draft saved')).toBeVisible({ timeout: 10000 });
    await expect(page.locator('.ld-section')).toHaveCount(before + 1);
    await page.reload();
    await expect(page.locator('.ld-section')).toHaveCount(before + 1);
    // Remove it again so the draft returns to the published layout.
    await page.getByRole('button', { name: 'Remove section' }).last().click();
    await expect(page.getByText('Draft saved')).toBeVisible({ timeout: 10000 });
    await expect(page.locator('.ld-section')).toHaveCount(before);
  });

  test('submissions queue lists pending submissions', async ({ page }) => {
    await page.goto('/wire-room/submissions');
    await expect(page.getByRole('tab', { name: /Pending/ })).toBeVisible();
  });

  test('a reader\'s photo and manuscript reach the editor and the photo can be printed', async ({ page, browser }) => {
    const headline = `E2E own story ${Date.now()}`;
    const ctx = await browser.newContext({ storageState: { cookies: [], origins: [] } });
    const reader = await ctx.newPage();
    await reader.goto('/submit-story');
    const photo = await reader.evaluate(() => {
      const c = document.createElement('canvas'); c.width = 3000; c.height = 2000;
      const g = c.getContext('2d')!; g.fillStyle = '#b98'; g.fillRect(0, 0, 3000, 2000); g.fillStyle = '#333'; g.fillRect(900, 500, 1200, 900);
      return c.toDataURL('image/png').split(',')[1];
    });
    const picker = reader.locator('#sub-files');
    await picker.setInputFiles({ name: 'virus.exe', mimeType: 'application/octet-stream', buffer: Buffer.from('MZ') });
    await expect(reader.getByText(/“virus.exe” can't be attached/)).toBeVisible();
    await picker.setInputFiles([
      { name: 'porch.png', mimeType: 'image/png', buffer: Buffer.from(photo, 'base64') },
      { name: 'my-story.txt', mimeType: 'text/plain', buffer: Buffer.from('Once upon a time in Redlands...') }
    ]);
    await expect(reader.getByText('porch.jpg')).toBeVisible();
    await expect(reader.getByText('my-story.txt')).toBeVisible();
    await reader.getByLabel(/Suggested headline/i).fill(headline);
    await reader.waitForTimeout(3500);
    await reader.getByRole('button', { name: /Send to the Editor/i }).click();
    await expect(reader.getByText(/Thank you for sharing some good news/)).toBeVisible();
    await ctx.close();

    await page.goto('/wire-room/submissions');
    await page.getByRole('button', { name: headline }).click();
    const thumb = page.getByRole('img', { name: /Photo from the reader/ });
    await expect.poll(() => thumb.evaluate((i: HTMLImageElement) => i.naturalWidth)).toBe(2400); // shrunk from 3000
    const download = page.waitForEvent('download');
    await page.getByRole('link', { name: 'Download my-story.txt' }).click();
    expect((await download).suggestedFilename()).toBe('my-story.txt');

    await page.getByLabel('News source').fill('Our readers');
    await page.getByLabel('Print this photo with the story').check();
    await page.getByRole('button', { name: 'Publish as Story' }).click();
    await expect(page.getByText('Enter the article link before publishing.')).toBeVisible();
    await page.getByLabel('Article link').fill(`https://example.org/e2e-own-${Date.now()}`);
    await page.getByRole('button', { name: 'Publish as Story' }).click();
    await expect(page.getByText(/Published as story #/)).toBeVisible();
    const feed = await (await page.request.get('/api/public/feed')).json();
    const story = feed.items.map((i: { story: { headline: string; imageUrl: string } }) => i.story).find((x: { headline: string } | null) => x?.headline === headline);
    expect(story.imageUrl).toMatch(/^\/media\/[0-9a-f]{32}\.jpg$/);
    expect((await page.request.get(story.imageUrl)).status()).toBe(200);
  });

  test('analytics page loads with charts and CSV export', async ({ page }) => {
    await page.goto('/wire-room/analytics');
    await expect(page.getByText('Estimated visitors').first()).toBeVisible();
    const href = await page.getByRole('link', { name: /Daily CSV/ }).getAttribute('href');
    const csv = await page.request.get(href!);
    expect(csv.status()).toBe(200);
    expect(await csv.text()).toContain('Date');
  });
});

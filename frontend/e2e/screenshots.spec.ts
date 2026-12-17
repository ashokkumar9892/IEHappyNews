import { test } from '@playwright/test';

/** Captures review screenshots into ../screenshots at the four required widths. */
const widths = [375, 768, 1366, 1920];
const publicPages = [
  { name: 'homepage', path: '/' },
  { name: 'back-issues', path: '/back-issues' },
  { name: 'submit-story', path: '/submit-story' },
  { name: 'section-riverside', path: '/section/riverside-county' }
];
const adminPages = [
  { name: 'admin-dashboard', path: '/wire-room' },
  { name: 'admin-add-story', path: '/wire-room/stories/new' },
  { name: 'admin-stories', path: '/wire-room/stories' },
  { name: 'admin-advertisements', path: '/wire-room/advertisements' },
  { name: 'admin-layout-designer', path: '/wire-room/layout' },
  { name: 'admin-submissions', path: '/wire-room/submissions' },
  { name: 'admin-analytics', path: '/wire-room/analytics' },
  { name: 'admin-settings', path: '/wire-room/settings' }
];

test.describe('screenshots: public', () => {
  for (const w of widths) {
    for (const p of publicPages) {
      test(`${p.name} @ ${w}`, async ({ page }) => {
        await page.setViewportSize({ width: w, height: 900 });
        await page.goto(p.path);
        await page.waitForLoadState('networkidle');
        await page.evaluate(() => document.fonts.ready);
        await page.screenshot({ path: `../screenshots/${p.name}-${w}.jpg`, fullPage: true, type: 'jpeg', quality: 80 });
      });
    }
  }
});

test.describe('screenshots: wire room', () => {
  test.use({ storageState: 'e2e/.auth/admin.json' });
  for (const w of [375, 1366]) {
    for (const p of adminPages) {
      test(`${p.name} @ ${w}`, async ({ page }) => {
        await page.setViewportSize({ width: w, height: 900 });
        await page.goto(p.path);
        await page.waitForLoadState('networkidle');
        await page.screenshot({ path: `../screenshots/${p.name}-${w}.jpg`, fullPage: true, type: 'jpeg', quality: 80 });
      });
    }
  }
});

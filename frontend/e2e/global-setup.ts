import { request, type FullConfig } from '@playwright/test';

/** Ensures an administrator exists (first-time setup on a fresh local database) and saves a signed-in session. */
export default async function globalSetup(config: FullConfig) {
  const baseURL = config.projects[0].use.baseURL as string;
  const email = process.env['E2E_ADMIN_EMAIL'];
  const password = process.env['E2E_ADMIN_PASSWORD'];
  if (!email || !password) throw new Error('Set E2E_ADMIN_EMAIL and E2E_ADMIN_PASSWORD (see e2e/README.md).');

  const ctx = await request.newContext({ baseURL });
  await ctx.get('/api/auth/csrf');
  const xsrf = async () => (await ctx.storageState()).cookies.find(c => c.name === 'XSRF-TOKEN')?.value ?? '';

  const status = await (await ctx.get('/api/auth/setup-status')).json();
  if (status.setupRequired) {
    const token = process.env['E2E_SETUP_TOKEN'];
    if (!token) throw new Error('This site has no administrator yet. Set E2E_SETUP_TOKEN to the token printed in the API log.');
    const r = await ctx.post('/api/auth/setup', { data: { setupToken: token, email, password, displayName: 'E2E Editor' }, headers: { 'X-XSRF-TOKEN': await xsrf() } });
    if (!r.ok()) throw new Error(`Setup failed: ${r.status()} ${await r.text()}`);
  } else {
    const r = await ctx.post('/api/auth/login', { data: { email, password, rememberMe: true }, headers: { 'X-XSRF-TOKEN': await xsrf() } });
    if (!r.ok()) throw new Error(`Login failed: ${r.status()} ${await r.text()}`);
  }
  await ctx.get('/api/auth/csrf');
  await ctx.storageState({ path: 'e2e/.auth/admin.json' });
  await ctx.dispose();
}

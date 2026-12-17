import {
  AngularNodeAppEngine,
  createNodeRequestHandler,
  isMainModule,
  writeResponseToNodeResponse,
} from '@angular/ssr/node';
import express from 'express';
import { createProxyMiddleware } from 'http-proxy-middleware';
import { join } from 'node:path';

/**
 * Production web server for the public site and the Wire Room.
 *  - Serves the compiled Angular browser files with long-lived caching.
 *  - Proxies /api, /media, /sitemap.xml and /robots.txt to the ASP.NET Core backend (API_INTERNAL_URL),
 *    preserving the visitor's Host header so the backend can resolve the correct website.
 *  - Server-side renders public pages.
 *
 * Environment variables:
 *   PORT                (default 4000)
 *   API_INTERNAL_URL    (default http://localhost:5080)
 *   ALLOWED_HOSTS       comma-separated hostnames allowed for SSR, e.g. "iehappynews.com,www.iehappynews.com"
 */
const browserDistFolder = join(import.meta.dirname, '../browser');
const apiUrl = process.env['API_INTERNAL_URL'] || 'http://localhost:5080';
const allowedHosts = (process.env['ALLOWED_HOSTS'] || 'localhost,127.0.0.1')
  .split(',').map(h => h.trim()).filter(Boolean);

const app = express();
app.disable('x-powered-by');
app.set('trust proxy', 'loopback');
// X-Forwarded-Host/Proto come from IIS/Azure in front of Node (validated against allowedHosts);
// X-Forwarded-For is appended below so the backend sees the visitor's address.
const angularApp = new AngularNodeAppEngine({
  allowedHosts,
  trustProxyHeaders: ['x-forwarded-host', 'x-forwarded-proto', 'x-forwarded-port', 'x-forwarded-for']
});

// Record the real client address so the backend can rate-limit and count visitors correctly.
app.use((req, _res, next) => {
  const remote = req.socket.remoteAddress ?? '';
  const prior = req.headers['x-forwarded-for'];
  req.headers['x-forwarded-for'] = prior ? `${prior}, ${remote}` : remote;
  next();
});

const backendPaths = ['/api', '/media', '/sitemap.xml', '/robots.txt'];
app.use(createProxyMiddleware({
  target: apiUrl,
  changeOrigin: false,
  pathFilter: (path) => backendPaths.some(p => path === p || path.startsWith(p + '/') || path.startsWith(p + '?')),
  on: {
    proxyReq: (proxyReq, req) => {
      proxyReq.setHeader('X-Forwarded-Host', req.headers['x-forwarded-host'] as string || req.headers.host || '');
      proxyReq.setHeader('X-Forwarded-Proto', (req.headers['x-forwarded-proto'] as string) || ((req.socket as { encrypted?: boolean }).encrypted ? 'https' : 'http'));
    }
  }
}));

// Security headers for HTML responses.
app.use((_req, res, next) => {
  res.setHeader('X-Content-Type-Options', 'nosniff');
  res.setHeader('X-Frame-Options', 'SAMEORIGIN');
  res.setHeader('Referrer-Policy', 'strict-origin-when-cross-origin');
  res.setHeader('Permissions-Policy', 'camera=(), microphone=(), geolocation=(), payment=()');
  res.setHeader('Content-Security-Policy', [
    "default-src 'self'",
    "img-src 'self' data: https:",
    "style-src 'self' 'unsafe-inline'",
    "font-src 'self' data:",
    "script-src 'self' 'unsafe-inline'",
    "connect-src 'self'",
    "frame-src 'self'",
    "frame-ancestors 'self'",
    "base-uri 'self'",
    "form-action 'self'",
    "object-src 'none'"
  ].join('; '));
  next();
});

app.use(express.static(browserDistFolder, { maxAge: '1y', index: false, redirect: false }));

app.use((req, res, next) => {
  angularApp
    .handle(req)
    .then((response) => (response ? writeResponseToNodeResponse(response, res) : next()))
    .catch(next);
});

if (isMainModule(import.meta.url) || process.env['pm_id']) {
  const port = process.env['PORT'] || 4000;
  app.listen(port, (error) => {
    if (error) throw error;
    console.log(`IE Happy News web server listening on http://localhost:${port} (API: ${apiUrl})`);
  });
}

export const reqHandler = createNodeRequestHandler(app);

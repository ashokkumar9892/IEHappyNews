import { RenderMode, ServerRoute } from '@angular/ssr';

/**
 * Public newspaper pages are rendered on the server for search engines and fast first paint.
 * The Wire Room is rendered in the browser only (no SEO value, private data).
 */
export const serverRoutes: ServerRoute[] = [
  { path: 'wire-room', renderMode: RenderMode.Client },
  { path: 'wire-room/**', renderMode: RenderMode.Client },
  { path: '**', renderMode: RenderMode.Server }
];

import { HttpClient, HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { PLATFORM_ID, REQUEST, inject } from '@angular/core';
import { isPlatformServer } from '@angular/common';
import { catchError, switchMap, throwError } from 'rxjs';
import { API_INTERNAL_URL } from './tokens';

/**
 * During server-side rendering, relative API calls are sent directly to the backend.
 * The visitor's hostname is forwarded so the backend resolves the correct website (tenant).
 */
export const serverApiInterceptor: HttpInterceptorFn = (req, next) => {
  if (!isPlatformServer(inject(PLATFORM_ID)) || !req.url.startsWith('/')) return next(req);
  const base = inject(API_INTERNAL_URL);
  const request = inject(REQUEST, { optional: true });
  const headers: Record<string, string> = {};
  if (request) {
    const url = new URL(request.url);
    headers['X-Forwarded-Host'] = request.headers.get('x-forwarded-host') ?? url.host;
    headers['X-Forwarded-Proto'] = request.headers.get('x-forwarded-proto') ?? url.protocol.replace(':', '');
    const fwdFor = request.headers.get('x-forwarded-for');
    if (fwdFor) headers['X-Forwarded-For'] = fwdFor;
  }
  return next(req.clone({ url: base.replace(/\/$/, '') + req.url, setHeaders: headers }));
};

/** When a CSRF token has expired, fetch a fresh one and retry the request once. */
export const csrfRetryInterceptor: HttpInterceptorFn = (req, next) => {
  const http = inject(HttpClient);
  return next(req).pipe(
    catchError((err: unknown) => {
      if (err instanceof HttpErrorResponse && err.status === 400 && err.error?.type === 'csrf' && !req.headers.has('X-Csrf-Retry')) {
        return http.get('/api/auth/csrf').pipe(switchMap(() => next(req.clone({ setHeaders: { 'X-Csrf-Retry': '1' } }))));
      }
      return throwError(() => err);
    })
  );
};

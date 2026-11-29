import { HttpClient, HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, switchMap, throwError } from 'rxjs';
import { AuthService } from '../services/auth.service';

/**
 * - Sends cookies with every API call (session + XSRF).
 * - If the XSRF token is stale, fetches a fresh one and retries once through the full chain, so
 *   Angular's XSRF support attaches the new token.
 * - On 401 for a normal API call, ends the session and returns to the login page.
 */
export const apiInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(AuthService);
  const http = inject(HttpClient);

  return next(req.clone({ withCredentials: true })).pipe(
    catchError((err: unknown) => {
      if (!(err instanceof HttpErrorResponse)) return throwError(() => err);

      const isAuthProbe = req.url.endsWith('/api/auth/me') || req.url.endsWith('/api/auth/csrf');

      if (err.status === 400 && err.error?.code === 'CSRF_INVALID' && !req.headers.has('X-Retry')) {
        const retry = req.clone({ headers: req.headers.delete('X-XSRF-TOKEN').set('X-Retry', '1') });
        return http.get('/api/auth/csrf').pipe(switchMap(() => http.request(retry)));
      }

      if (err.status === 401 && !isAuthProbe) {
        void auth.handleSessionEnded();
      }
      return throwError(() => err);
    }),
  );
};

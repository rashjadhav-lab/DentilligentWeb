import { HttpErrorResponse } from '@angular/common/http';
import { ApiProblem } from '../models/api.models';

export interface ReadableError {
  code: string;
  message: string;
  retryAfterSeconds?: number;
}

/** Turns any HTTP failure into a short message a client can act on. Never shows stack traces. */
export function readError(err: unknown): ReadableError {
  if (err instanceof HttpErrorResponse) {
    if (err.status === 0) {
      return { code: 'NETWORK', message: 'Cannot reach the server. Check your internet connection and try again.' };
    }
    const p = (err.error ?? {}) as ApiProblem;
    if (p.errors) {
      const first = Object.values(p.errors).flat()[0];
      return { code: 'VALIDATION', message: first ?? 'Please check what you entered.' };
    }
    if (p.code) {
      return { code: p.code, message: p.title ?? 'Something went wrong.', retryAfterSeconds: p.retryAfterSeconds };
    }
    if (err.status >= 500) {
      return { code: 'SERVER', message: 'Something went wrong on our side. Please try again in a moment.' };
    }
  }
  return { code: 'UNKNOWN', message: 'Something went wrong. Please try again.' };
}

/** "jane.doe@example.com" → "j***@example.com" for display on shared screens. */
export function maskEmail(email: string): string {
  const e = email.trim();
  const at = e.indexOf('@');
  return at <= 0 ? e : `${e[0]}***${e.slice(at)}`;
}

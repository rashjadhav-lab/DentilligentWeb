import { HttpErrorResponse } from '@angular/common/http';
import { maskEmail, readError } from './problem';

describe('readError', () => {
  it('explains network failures', () => {
    expect(readError(new HttpErrorResponse({ status: 0 })).code).toBe('NETWORK');
  });

  it('uses the API problem code, title and retry time', () => {
    const e = readError(new HttpErrorResponse({
      status: 429, error: { code: 'OTP_THROTTLED', title: 'Please wait 30 seconds', retryAfterSeconds: 30 },
    }));
    expect(e).toEqual({ code: 'OTP_THROTTLED', message: 'Please wait 30 seconds', retryAfterSeconds: 30 });
  });

  it('shows the first validation message', () => {
    const e = readError(new HttpErrorResponse({ status: 400, error: { errors: { EmailAddress: ['Enter a valid email address.'] } } }));
    expect(e.message).toBe('Enter a valid email address.');
  });

  it('never exposes server internals on 500', () => {
    const e = readError(new HttpErrorResponse({ status: 500, error: 'System.Exception at line 42' }));
    expect(e.message).not.toContain('System.Exception');
  });
});

describe('maskEmail', () => {
  it('hides the local part', () => {
    expect(maskEmail('jane.doe@example.com')).toBe('j***@example.com');
    expect(maskEmail('  x@y.io ')).toBe('x***@y.io');
  });
});

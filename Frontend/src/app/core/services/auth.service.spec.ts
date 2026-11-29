import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router, provideRouter } from '@angular/router';
import { AuthService } from './auth.service';

describe('AuthService', () => {
  let auth: AuthService;
  let http: HttpTestingController;

  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    auth = TestBed.inject(AuthService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('init fetches the XSRF cookie, then restores an existing session', async () => {
    const done = auth.init();
    http.expectOne('/api/auth/csrf').flush(null);
    await Promise.resolve();
    http.expectOne('/api/auth/me').flush({ clientID: 7, name: 'Clinic', emailAddress: 'c@x.io', isAdmin: false, expiresAt: null });
    await done;
    expect(auth.user()?.clientID).toBe(7);
    expect(auth.isLoggedIn()).toBe(true);
  });

  it('init leaves the user signed out when there is no session', async () => {
    const done = auth.init();
    http.expectOne('/api/auth/csrf').flush(null);
    await Promise.resolve();
    http.expectOne('/api/auth/me').flush({}, { status: 401, statusText: 'Unauthorized' });
    await done;
    expect(auth.isLoggedIn()).toBe(false);
  });

  it('sendOtp stores the pending login with a masked email only', () => {
    auth.sendOtp(' jane@example.com ').subscribe();
    const req = http.expectOne('/api/auth/send-otp');
    expect(req.request.body).toEqual({ emailAddress: 'jane@example.com' });
    req.flush({ success: true, message: '', otpRequestId: 'a'.repeat(32), resendAfterSeconds: 60, expiresInSeconds: 300 });

    expect(auth.pending()?.maskedEmail).toBe('j***@example.com');
    expect(sessionStorage.getItem('cp.pendingLogin')).not.toContain('jane@example.com');
  });

  it('verifyOtp with a single account signs the user in and clears the pending login', () => {
    auth.sendOtp('jane@example.com').subscribe();
    http.expectOne('/api/auth/send-otp').flush({ success: true, message: '', otpRequestId: 'b'.repeat(32), resendAfterSeconds: 60, expiresInSeconds: 300 });

    auth.verifyOtp('123456').subscribe();
    const req = http.expectOne('/api/auth/verify-otp');
    expect(req.request.body).toEqual({ otpRequestId: 'b'.repeat(32), otp: '123456' });
    req.flush({ success: true, message: 'Login successful', requiresAccountSelection: false, accounts: null, selectionToken: null,
      expiresAt: new Date(Date.now() + 1_800_000).toISOString(),
      client: { clientID: 3, name: 'Dr Clinic', emailAddress: 'jane@example.com', isAdmin: true } });

    expect(auth.user()?.clientID).toBe(3);
    expect(auth.isAdmin()).toBe(true);
    expect(auth.pending()).toBeNull();
  });

  it('verifyOtp with a shared email stores the account choice instead of signing in', () => {
    auth.verifyOtp('123456').subscribe();
    http.expectOne('/api/auth/verify-otp').flush({ success: true, message: '', client: null, requiresAccountSelection: true,
      accounts: [{ clientID: 1, name: 'A', city: 'Pune' }, { clientID: 2, name: 'B', city: 'Pune' }],
      selectionToken: 'tok', expiresAt: null });

    expect(auth.isLoggedIn()).toBe(false);
    expect(auth.selection()?.accounts.length).toBe(2);
  });

  it('logout calls the API, clears the user and goes to the login page', async () => {
    const router = TestBed.inject(Router);
    const nav = vi.spyOn(router, 'navigate').mockResolvedValue(true);
    auth.user.set({ clientID: 1, name: 'A', emailAddress: 'a@b.io', isAdmin: false, expiresAt: null });

    const done = auth.logout();
    http.expectOne('/api/auth/logout').flush(null);
    await done;

    expect(auth.isLoggedIn()).toBe(false);
    expect(nav).toHaveBeenCalledWith(['/login']);
  });

  it('ignores a tampered pending login from storage', () => {
    sessionStorage.setItem('cp.pendingLogin', JSON.stringify({ requestId: '<script>', maskedEmail: 'x' }));
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])] });
    expect(TestBed.inject(AuthService).pending()).toBeNull();
    TestBed.inject(HttpTestingController).verify();
  });
});

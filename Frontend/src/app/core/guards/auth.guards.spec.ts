import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRouteSnapshot, Router, RouterStateSnapshot, UrlTree, provideRouter } from '@angular/router';
import { adminGuard, authGuard, guestGuard, pendingOtpGuard } from './auth.guards';
import { AuthService } from '../services/auth.service';

describe('route guards', () => {
  let auth: AuthService;
  const run = (guard: typeof authGuard, url = '/dashboard') =>
    TestBed.runInInjectionContext(() => guard({} as ActivatedRouteSnapshot, { url } as RouterStateSnapshot));
  const path = (r: unknown) => TestBed.inject(Router).serializeUrl(r as UrlTree);

  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])] });
    auth = TestBed.inject(AuthService);
  });

  const signIn = (isAdmin: boolean) =>
    auth.user.set({ clientID: 1, name: 'A', emailAddress: 'a@b.io', isAdmin, expiresAt: null });

  it('authGuard sends anonymous users to login with a return URL', () => {
    expect(path(run(authGuard, '/profile'))).toBe('/login?returnUrl=%2Fprofile');
  });

  it('authGuard lets signed-in users through', () => {
    signIn(false);
    expect(run(authGuard)).toBe(true);
  });

  it('adminGuard blocks normal clients and allows admins', () => {
    signIn(false);
    expect(path(run(adminGuard))).toBe('/dashboard');
    signIn(true);
    expect(run(adminGuard)).toBe(true);
  });

  it('guestGuard keeps signed-in users away from the login page', () => {
    expect(run(guestGuard)).toBe(true);
    signIn(false);
    expect(path(run(guestGuard))).toBe('/dashboard');
  });

  it('pendingOtpGuard needs a login in progress', () => {
    expect(path(run(pendingOtpGuard))).toBe('/login');
    auth.pending.set({ requestId: 'a'.repeat(32), maskedEmail: 'a***@b.io', resendAvailableAt: 0, expiresAt: Date.now() + 1000 });
    expect(run(pendingOtpGuard)).toBe(true);
  });
});

import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, firstValueFrom, tap } from 'rxjs';
import {
  AccountChoice,
  ClientSummary,
  MeResponse,
  OtpSentResponse,
  VerifyOtpResponse,
} from '../models/api.models';
import { maskEmail } from '../utils/problem';
import { ToastService } from './toast.service';

export interface CurrentUser extends ClientSummary {
  expiresAt: number | null; // epoch ms
}

/** Login attempt in progress. Holds no secret: the request ID is useless without the emailed code. */
export interface PendingLogin {
  requestId: string;
  maskedEmail: string;
  resendAvailableAt: number; // epoch ms
  expiresAt: number; // epoch ms
}

export interface AccountSelection {
  accounts: AccountChoice[];
  selectionToken: string;
}

const PENDING_KEY = 'cp.pendingLogin';

/**
 * Single source of truth for who is logged in. The session token lives in an HttpOnly cookie the
 * browser sends automatically; this service never sees or stores it.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);
  private expiryTimer: ReturnType<typeof setTimeout> | undefined;

  readonly user = signal<CurrentUser | null>(null);
  readonly isLoggedIn = computed(() => this.user() !== null);
  readonly isAdmin = computed(() => this.user()?.isAdmin ?? false);
  readonly pending = signal<PendingLogin | null>(readPending());
  readonly selection = signal<AccountSelection | null>(null);

  /** Runs once before the first route: gets the XSRF cookie and restores an existing session. */
  async init(): Promise<void> {
    try {
      await firstValueFrom(this.http.get('/api/auth/csrf'));
    } catch {
      /* API down: pages show their own errors */
    }
    await this.refresh();
  }

  /** Asks the server who is logged in. Returns false when there is no valid session. */
  async refresh(): Promise<boolean> {
    try {
      const me = await firstValueFrom(this.http.get<MeResponse>('/api/auth/me'));
      this.setUser(me, me.expiresAt);
      return true;
    } catch {
      this.clearUser();
      return false;
    }
  }

  sendOtp(email: string): Observable<OtpSentResponse> {
    return this.http
      .post<OtpSentResponse>('/api/auth/send-otp', { emailAddress: email.trim() })
      .pipe(tap((r) => this.setPending(r, maskEmail(email))));
  }

  resendOtp(): Observable<OtpSentResponse> {
    const p = this.pending();
    return this.http
      .post<OtpSentResponse>('/api/auth/resend-otp', { otpRequestId: p?.requestId ?? '' })
      .pipe(tap((r) => this.setPending(r, p?.maskedEmail ?? '')));
  }

  /** Pushes the resend button's countdown when the server says "wait N seconds". */
  delayResend(seconds: number): void {
    const p = this.pending();
    if (p) this.savePending({ ...p, resendAvailableAt: Date.now() + seconds * 1000 });
  }

  verifyOtp(code: string): Observable<VerifyOtpResponse> {
    return this.http
      .post<VerifyOtpResponse>('/api/auth/verify-otp', { otpRequestId: this.pending()?.requestId ?? '', otp: code })
      .pipe(tap((r) => this.afterVerify(r)));
  }

  selectAccount(clientId: number): Observable<VerifyOtpResponse> {
    return this.http
      .post<VerifyOtpResponse>('/api/auth/select-account', {
        selectionToken: this.selection()?.selectionToken ?? '',
        clientId,
      })
      .pipe(tap((r) => this.afterVerify(r)));
  }

  async logout(): Promise<void> {
    try {
      await firstValueFrom(this.http.post('/api/auth/logout', {}));
    } catch {
      /* already logged out server-side */
    }
    this.clearUser();
    await this.router.navigate(['/login']);
    this.toast.info('You have been signed out.');
  }

  /** Called by the interceptor on a 401 and by the expiry timer. */
  async handleSessionEnded(): Promise<void> {
    if (!this.isLoggedIn()) return;
    this.clearUser();
    await this.router.navigate(['/login']);
    this.toast.info('Your session has ended. Please sign in again.');
  }

  cancelLogin(): void {
    this.savePending(null);
    this.selection.set(null);
  }

  // ---------------------------------------------------------------------------

  private afterVerify(r: VerifyOtpResponse): void {
    if (r.client) {
      this.setUser(r.client, r.expiresAt);
      this.savePending(null);
      this.selection.set(null);
    } else if (r.requiresAccountSelection && r.accounts && r.selectionToken) {
      this.savePending(null);
      this.selection.set({ accounts: r.accounts, selectionToken: r.selectionToken });
    }
  }

  private setUser(c: ClientSummary, expiresAt: string | null): void {
    const exp = expiresAt ? Date.parse(expiresAt.endsWith('Z') || expiresAt.includes('+') ? expiresAt : expiresAt + 'Z') : null;
    this.user.set({
      clientID: c.clientID,
      name: c.name,
      emailAddress: c.emailAddress,
      isAdmin: c.isAdmin,
      expiresAt: Number.isFinite(exp) ? exp : null,
    });
    this.scheduleExpiryCheck();
  }

  private clearUser(): void {
    clearTimeout(this.expiryTimer);
    this.user.set(null);
  }

  /**
   * Automatic logout. When the token's expiry time arrives, ask the server again: if the user was
   * active the server will have renewed the cookie and we get a new expiry; otherwise we log out.
   */
  private scheduleExpiryCheck(): void {
    clearTimeout(this.expiryTimer);
    const exp = this.user()?.expiresAt;
    if (!exp) return;
    const delay = Math.max(1000, exp - Date.now() + 1000);
    this.expiryTimer = setTimeout(async () => {
      if (!(await this.refreshQuietly())) await this.endExpired();
    }, Math.min(delay, 2_147_000_000));
  }

  private async refreshQuietly(): Promise<boolean> {
    try {
      const me = await firstValueFrom(this.http.get<MeResponse>('/api/auth/me'));
      this.setUser(me, me.expiresAt);
      return true;
    } catch {
      return false;
    }
  }

  private async endExpired(): Promise<void> {
    if (!this.isLoggedIn()) return;
    this.clearUser();
    await this.router.navigate(['/login']);
    this.toast.info('Your session expired. Please sign in again.');
  }

  private setPending(r: OtpSentResponse, maskedEmail: string): void {
    const now = Date.now();
    this.savePending({
      requestId: r.otpRequestId,
      maskedEmail,
      resendAvailableAt: now + r.resendAfterSeconds * 1000,
      expiresAt: now + r.expiresInSeconds * 1000,
    });
  }

  private savePending(p: PendingLogin | null): void {
    this.pending.set(p);
    try {
      if (p) sessionStorage.setItem(PENDING_KEY, JSON.stringify(p));
      else sessionStorage.removeItem(PENDING_KEY);
    } catch {
      /* storage blocked: keep in memory only */
    }
  }
}

function readPending(): PendingLogin | null {
  try {
    const raw = sessionStorage.getItem(PENDING_KEY);
    const p = raw ? (JSON.parse(raw) as PendingLogin) : null;
    return p && /^[0-9a-f]{32}$/.test(p.requestId) ? p : null;
  } catch {
    return null;
  }
}

import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AuthService } from '../../../core/services/auth.service';
import { ToastService } from '../../../core/services/toast.service';
import { readError } from '../../../core/utils/problem';
import { AuthLayoutComponent } from '../../../shared/auth-layout/auth-layout.component';
import { OtpInputComponent } from '../../../shared/otp-input/otp-input.component';

@Component({
  selector: 'app-otp-verification',
  imports: [AuthLayoutComponent, OtpInputComponent, RouterLink],
  template: `
    <app-auth-layout>
      <a class="back" routerLink="/login" (click)="auth.cancelLogin()">← Use a different email</a>
      <h1 class="title">Check your email</h1>
      <p class="subtitle">
        If <strong>{{ auth.pending()?.maskedEmail }}</strong> is registered, we've sent a 6-digit code to it.
        Enter it below.
      </p>

      <form (submit)="$event.preventDefault(); verify()" novalidate>
        <app-otp-input
          [(value)]="code"
          [disabled]="loading() || expired() || locked()"
          [invalid]="!!error()"
          (completed)="verify()"
        />

        <div class="meta">
          @if (expired()) {
            <span class="meta__warn">Code expired</span>
          } @else {
            <span>Code expires in <strong class="tabular">{{ expiresLabel() }}</strong></span>
          }
        </div>

        @if (error()) {
          <div class="alert alert--error" role="alert">{{ error() }}</div>
        }

        <button class="btn btn--primary btn--block" type="submit"
                [disabled]="loading() || code().length !== 6 || code().includes(' ') || expired() || locked()">
          @if (loading()) { <span class="spinner" aria-hidden="true"></span> Verifying… } @else { Verify and sign in }
        </button>
      </form>

      <div class="resend">
        <span>Didn't get it? Check your spam folder, or</span>
        @if (resendIn() > 0) {
          <span class="resend__wait">resend in <strong class="tabular">{{ resendIn() }}s</strong></span>
        } @else {
          <button type="button" class="link" (click)="resend()" [disabled]="resending()">
            {{ resending() ? 'sending…' : 'send a new code' }}
          </button>
        }
      </div>
    </app-auth-layout>
  `,
  styles: `
    .back { display: inline-block; margin-bottom: 18px; font-size: 14px; }
    .meta { display: flex; justify-content: center; font-size: 14px; color: var(--muted); margin: 14px 0 4px; }
    .meta__warn { color: var(--danger); font-weight: 600; }
    .resend { margin-top: 22px; font-size: 14px; color: var(--muted); text-align: center; display: flex; flex-wrap: wrap;
      justify-content: center; gap: 4px; }
    .resend__wait { color: var(--text); }
  `,
})
export class OtpVerificationComponent {
  protected readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly toast = inject(ToastService);

  protected readonly code = signal('');
  protected readonly loading = signal(false);
  protected readonly resending = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly locked = signal(false);
  private readonly now = signal(Date.now());

  protected readonly resendIn = computed(() =>
    Math.max(0, Math.ceil(((this.auth.pending()?.resendAvailableAt ?? 0) - this.now()) / 1000)),
  );
  private readonly expiresIn = computed(() =>
    Math.max(0, Math.ceil(((this.auth.pending()?.expiresAt ?? 0) - this.now()) / 1000)),
  );
  protected readonly expired = computed(() => this.expiresIn() === 0);
  protected readonly expiresLabel = computed(() => {
    const s = this.expiresIn();
    return `${Math.floor(s / 60)}:${String(s % 60).padStart(2, '0')}`;
  });

  constructor() {
    const timer = setInterval(() => this.now.set(Date.now()), 1000);
    inject(DestroyRef).onDestroy(() => clearInterval(timer));
  }

  protected verify(): void {
    const code = this.code();
    if (this.loading() || !/^\d{6}$/.test(code) || this.expired() || this.locked()) return;

    this.loading.set(true);
    this.error.set(null);
    this.auth.verifyOtp(code).subscribe({
      next: (r) => {
        this.loading.set(false);
        if (r.requiresAccountSelection) {
          void this.router.navigate(['/login/select-account']);
        } else {
          this.toast.success(`Welcome${r.client?.name ? ', ' + r.client.name : ''}.`);
          void this.router.navigateByUrl(this.safeReturnUrl());
        }
      },
      error: (err) => {
        this.loading.set(false);
        const e = readError(err);
        this.error.set(e.message);
        if (e.code === 'OTP_LOCKED' || e.code === 'OTP_EXPIRED') this.locked.set(true);
        this.code.set('');
      },
    });
  }

  protected resend(): void {
    this.resending.set(true);
    this.error.set(null);
    this.auth.resendOtp().subscribe({
      next: () => {
        this.resending.set(false);
        this.locked.set(false);
        this.code.set('');
        this.toast.success('A new code is on its way.');
      },
      error: (err) => {
        this.resending.set(false);
        const e = readError(err);
        if (e.retryAfterSeconds) this.auth.delayResend(e.retryAfterSeconds);
        this.error.set(e.message);
      },
    });
  }

  /** Only allow in-app paths, never another site (open-redirect protection). */
  private safeReturnUrl(): string {
    const url = this.route.snapshot.queryParamMap.get('returnUrl') ?? '';
    return url.startsWith('/') && !url.startsWith('//') && !url.startsWith('/login') ? url : '/dashboard';
  }
}

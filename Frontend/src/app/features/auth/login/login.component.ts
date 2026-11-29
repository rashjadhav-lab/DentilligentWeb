import { Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { AuthService } from '../../../core/services/auth.service';
import { readError } from '../../../core/utils/problem';
import { AuthLayoutComponent } from '../../../shared/auth-layout/auth-layout.component';

export const EMAIL_PATTERN = /^\s*[^@\s]+@[^@\s]+\.[^@\s]+\s*$/;

@Component({
  selector: 'app-login',
  imports: [ReactiveFormsModule, AuthLayoutComponent],
  template: `
    <app-auth-layout>
      <h1 class="title">Sign in</h1>
      <p class="subtitle">Enter the email address registered with Dentilligent. We'll email you a 6-digit code.</p>

      <form [formGroup]="form" (ngSubmit)="submit()" novalidate>
        <div class="field">
          <label for="email">Email address</label>
          <input
            id="email"
            type="email"
            autocomplete="email"
            inputmode="email"
            placeholder="name@clinic.com"
            [formControl]="email"
            [class.input--error]="showError()"
            [attr.aria-invalid]="showError()"
            aria-describedby="email-error"
            autofocus
          />
          @if (showError()) {
            <p id="email-error" class="field__error" role="alert">
              {{ email.hasError('required') ? 'Enter your email address.' : 'Enter a valid email address, like name@clinic.com.' }}
            </p>
          }
        </div>

        @if (error()) {
          <div class="alert alert--error" role="alert">{{ error() }}</div>
        }

        <button class="btn btn--primary btn--block" type="submit" [disabled]="loading()">
          @if (loading()) { <span class="spinner" aria-hidden="true"></span> Sending code… } @else { Send login code }
        </button>
      </form>

      <p class="note">For your security, the code expires after 5 minutes and can be used once.</p>
    </app-auth-layout>
  `,
})
export class LoginComponent {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  protected readonly email = new FormControl('', {
    nonNullable: true,
    validators: [Validators.required, Validators.maxLength(254), Validators.pattern(EMAIL_PATTERN)],
  });
  protected readonly form = new FormGroup({ email: this.email });
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);
  private readonly submitted = signal(false);

  protected showError(): boolean {
    return this.email.invalid && (this.submitted() || this.email.touched);
  }

  protected submit(): void {
    this.submitted.set(true);
    this.error.set(null);
    if (this.email.invalid || this.loading()) return;

    this.loading.set(true);
    this.auth.sendOtp(this.email.value).subscribe({
      next: () => {
        this.loading.set(false);
        void this.router.navigate(['/login/verify']);
      },
      error: (err) => {
        this.loading.set(false);
        this.error.set(readError(err).message);
      },
    });
  }
}

import { Component } from '@angular/core';

/** Two-panel sign-in layout: brand panel (hidden on phones) + content card. */
@Component({
  selector: 'app-auth-layout',
  template: `
    <div class="auth">
      <aside class="auth__brand" aria-hidden="true">
        <div class="brand">
          <span class="brand__mark">D</span>
          <span class="brand__name">Dentilligent</span>
        </div>
        <div class="auth__pitch">
          <h2>Client Portal</h2>
          <p>Your lab cases, scanner bookings and account details in one secure place.</p>
          <ul>
            <li>Secure sign-in with a one-time email code</li>
            <li>No passwords to remember</li>
            <li>Your data is visible only to you</li>
          </ul>
        </div>
        <p class="auth__foot">© Dentilligent Dental Laboratory</p>
      </aside>

      <main class="auth__main">
        <div class="brand brand--compact">
          <span class="brand__mark">D</span>
          <span class="brand__name">Dentilligent</span>
        </div>
        <section class="card auth__card">
          <ng-content />
        </section>
        <p class="auth__help">Need help signing in? Contact the Dentilligent lab team.</p>
      </main>
    </div>
  `,
  styles: `
    .auth { min-height: 100dvh; display: grid; grid-template-columns: minmax(320px, 44%) 1fr; }
    .auth__brand { background: linear-gradient(155deg, var(--brand-900), var(--brand-700) 60%, var(--accent-600));
      color: #fff; padding: 48px; display: flex; flex-direction: column; justify-content: space-between; }
    .auth__pitch h2 { font-size: 34px; margin: 0 0 12px; letter-spacing: -0.02em; }
    .auth__pitch p { font-size: 17px; opacity: .9; max-width: 380px; line-height: 1.5; }
    .auth__pitch ul { margin: 28px 0 0; padding: 0; list-style: none; display: grid; gap: 12px; }
    .auth__pitch li { padding-left: 28px; position: relative; opacity: .95; }
    .auth__pitch li::before { content: '✓'; position: absolute; left: 0; width: 18px; height: 18px; border-radius: 50%;
      background: rgba(255,255,255,.18); display: grid; place-items: center; font-size: 11px; top: 2px; }
    .auth__foot { opacity: .6; font-size: 13px; margin: 0; }
    .auth__main { display: flex; flex-direction: column; align-items: center; justify-content: center; padding: 32px 16px; gap: 20px; }
    .auth__card { width: 100%; max-width: 440px; padding: 36px 32px; }
    .auth__help { color: var(--muted); font-size: 13px; text-align: center; margin: 0; }
    .brand { display: flex; align-items: center; gap: 10px; font-weight: 700; font-size: 20px; }
    .brand__mark { width: 36px; height: 36px; border-radius: 10px; background: rgba(255,255,255,.16); display: grid;
      place-items: center; font-size: 18px; }
    .brand--compact { display: none; color: var(--brand-900); }
    .brand--compact .brand__mark { background: var(--brand-700); color: #fff; }
    @media (max-width: 860px) {
      .auth { grid-template-columns: 1fr; }
      .auth__brand { display: none; }
      .brand--compact { display: flex; }
      .auth__main { justify-content: flex-start; padding-top: 40px; }
      .auth__card { padding: 28px 20px; }
    }
  `,
})
export class AuthLayoutComponent {}

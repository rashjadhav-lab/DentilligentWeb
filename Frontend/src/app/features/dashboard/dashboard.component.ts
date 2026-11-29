import { Component, inject } from '@angular/core';
import { AuthService } from '../../core/services/auth.service';

/** Temporary landing page after login. The full dashboard and profile arrive in M7. */
@Component({
  selector: 'app-dashboard',
  template: `
    <header class="topbar">
      <div class="topbar__brand"><span class="mark">D</span> Dentilligent</div>
      <div class="topbar__user">
        <span class="topbar__name">{{ auth.user()?.name }}</span>
        <button type="button" class="btn btn--ghost" (click)="auth.logout()">Sign out</button>
      </div>
    </header>
    <main class="page">
      <section class="card welcome">
        <h1 class="title">Welcome, {{ auth.user()?.name || 'client' }}</h1>
        <p class="subtitle">You are signed in as Client ID <strong>{{ auth.user()?.clientID }}</strong>
          ({{ auth.user()?.emailAddress }}).</p>
        @if (auth.isAdmin()) { <p class="badge">Administrator</p> }
      </section>
    </main>
  `,
  styles: `
    .topbar { display: flex; justify-content: space-between; align-items: center; gap: 12px; padding: 12px 24px;
      background: var(--surface); border-bottom: 1px solid var(--border); }
    .topbar__brand { display: flex; align-items: center; gap: 10px; font-weight: 700; color: var(--brand-900); }
    .mark { width: 32px; height: 32px; border-radius: 9px; background: var(--brand-700); color: #fff; display: grid; place-items: center; }
    .topbar__user { display: flex; align-items: center; gap: 12px; }
    .topbar__name { font-weight: 500; }
    .page { max-width: 1100px; margin: 0 auto; padding: 32px 16px; }
    .welcome { padding: 28px; }
    .badge { display: inline-block; padding: 4px 10px; border-radius: 999px; background: var(--brand-50); color: var(--brand-700);
      font-size: 13px; font-weight: 600; margin: 8px 0 0; }
    @media (max-width: 600px) { .topbar__name { display: none; } .topbar { padding: 12px 16px; } }
  `,
})
export class DashboardComponent {
  protected readonly auth = inject(AuthService);
}

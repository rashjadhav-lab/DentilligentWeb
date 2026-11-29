import { Component, inject, signal } from '@angular/core';
import { ClientProfile } from '../../core/models/api.models';
import { ClientService } from '../../core/services/client.service';
import { readError } from '../../core/utils/problem';
import { PhonePipe } from '../../shared/format/format';

/** Read-only view of the client's own record. Changes are made by the lab in the existing system. */
@Component({
  selector: 'app-profile',
  imports: [PhonePipe],
  template: `
    <header class="head">
      <h1 class="title">My profile</h1>
      <p class="subtitle">The details Dentilligent holds for your account.</p>
    </header>

    @if (loading()) {
      <div class="sk" aria-busy="true" aria-label="Loading your profile"></div>
    } @else if (error()) {
      <section class="card state">
        <p>{{ error() }}</p>
        <button type="button" class="btn btn--primary" (click)="load()">Try again</button>
      </section>
    } @else if (p(); as p) {
      <div class="sections">
        <section class="card section">
          <h2>Account</h2>
          <dl>
            <div><dt>Client name</dt><dd>{{ p.name || '—' }}</dd></div>
            <div><dt>Client ID</dt><dd class="tabular">{{ p.clientID }}</dd></div>
            <div><dt>Account status</dt>
              <dd><span class="pill" [class.pill--ok]="p.isActive">{{ p.isActive ? 'Active' : 'Inactive' }}</span></dd></div>
            @if (p.isAdmin) { <div><dt>Role</dt><dd><span class="pill pill--brand">Administrator</span></dd></div> }
          </dl>
        </section>

        <section class="card section">
          <h2>Contact</h2>
          <dl>
            <div><dt>Registered email</dt><dd>{{ p.emailAddress || '—' }}</dd></div>
            <div><dt>Phone</dt><dd class="tabular">{{ (p.phone | phone) || '—' }}</dd></div>
            <div><dt>Other phone</dt><dd class="tabular">{{ (p.otherPhone | phone) || '—' }}</dd></div>
          </dl>
        </section>

        <section class="card section">
          <h2>Address</h2>
          <dl>
            <div><dt>Address</dt><dd class="pre">{{ p.address || '—' }}</dd></div>
            <div><dt>Area</dt><dd>{{ p.area || '—' }}</dd></div>
            <div><dt>City</dt><dd>{{ p.city || '—' }}</dd></div>
            <div><dt>State code</dt><dd>{{ p.stateCode || '—' }}</dd></div>
          </dl>
        </section>

        <section class="card section">
          <h2>Lab</h2>
          <dl>
            <div><dt>Scanner ID</dt><dd class="tabular">{{ p.scannerID ? p.scannerID : 'Not assigned' }}</dd></div>
          </dl>
        </section>
      </div>

      <p class="notice">
        Something out of date? Contact the Dentilligent lab team and they will update your record.
        For security, details cannot be changed from the portal.
      </p>
    }
  `,
  styles: `
    .head { margin-bottom: 20px; }
    .head .subtitle { margin: 0; }
    .sections { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 16px; }
    .section { padding: 22px 24px; }
    h2 { font-size: 16px; margin: 0 0 12px; color: var(--brand-900); }
    dl { margin: 0; }
    dl div { display: grid; grid-template-columns: 150px 1fr; gap: 12px; padding: 11px 0; border-top: 1px solid var(--border); }
    dl div:first-child { border-top: 0; padding-top: 0; }
    dt { color: var(--muted); font-size: 14px; }
    dd { margin: 0; font-weight: 500; overflow-wrap: anywhere; }
    .pre { white-space: pre-line; }
    .pill { display: inline-block; padding: 2px 10px; border-radius: 999px; font-size: 13px; font-weight: 600;
      background: #fff1e6; color: #9a3412; }
    .pill--ok { background: #e7f6ee; color: var(--success); }
    .pill--brand { background: var(--brand-50); color: var(--brand-700); }
    .notice { margin-top: 20px; color: var(--muted); font-size: 14px; }
    .state { padding: 24px; }
    .sk { height: 360px; border-radius: 14px; background: linear-gradient(90deg, #e9edf2, #f4f6f9, #e9edf2);
      background-size: 200% 100%; animation: shimmer 1.2s infinite; }
    @keyframes shimmer { to { background-position: -200% 0; } }
    @media (max-width: 860px) { .sections { grid-template-columns: 1fr; } }
    @media (max-width: 480px) { dl div { grid-template-columns: 1fr; gap: 2px; } .section { padding: 18px; } }
  `,
})
export class ProfileComponent {
  private readonly clients = inject(ClientService);
  protected readonly p = signal<ClientProfile | null>(null);
  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);

  constructor() {
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.error.set(null);
    this.clients.profile().subscribe({
      next: (p) => {
        this.p.set(p);
        this.loading.set(false);
      },
      error: (err) => {
        this.error.set(readError(err).message);
        this.loading.set(false);
      },
    });
  }
}

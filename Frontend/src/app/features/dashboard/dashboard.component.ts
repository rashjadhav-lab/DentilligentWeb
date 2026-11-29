import { Component, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { ClientDashboard } from '../../core/models/api.models';
import { ClientService } from '../../core/services/client.service';
import { readError } from '../../core/utils/problem';
import { PhonePipe, greeting, joinParts } from '../../shared/format/format';

@Component({
  selector: 'app-dashboard',
  imports: [DatePipe, PhonePipe, RouterLink],
  template: `
    @if (loading()) {
      <div class="skeleton" aria-busy="true" aria-label="Loading your dashboard">
        <div class="sk sk--title"></div>
        <div class="grid"><div class="sk sk--card"></div><div class="sk sk--card"></div><div class="sk sk--card"></div><div class="sk sk--card"></div></div>
        <div class="sk sk--panel"></div>
      </div>
    } @else if (error()) {
      <section class="card state">
        <h1 class="title">We couldn't load your dashboard</h1>
        <p class="subtitle">{{ error() }}</p>
        <button type="button" class="btn btn--primary" (click)="load()">Try again</button>
      </section>
    } @else if (data(); as d) {
      <header class="head">
        <div>
          <p class="eyebrow">{{ hello }}</p>
          <h1 class="title">{{ d.profile.name || 'Welcome' }}</h1>
          <p class="subtitle">
            Client ID {{ d.profile.clientID }}
            @if (d.lastSignInAt) { · Last sign-in {{ d.lastSignInAt | date: 'd MMM y, h:mm a' }} }
            @else { · First sign-in to the portal }
          </p>
        </div>
        <a class="btn btn--ghost" routerLink="/profile">View full profile</a>
      </header>

      @if (!d.profile.isActive) {
        <div class="banner banner--warn" role="status">
          <strong>Your account is currently inactive.</strong>
          Please contact the Dentilligent lab team if you would like to place new orders.
        </div>
      }

      <section class="grid" aria-label="Account summary">
        <article class="card stat">
          <span class="stat__label">Client ID</span>
          <span class="stat__value tabular">{{ d.profile.clientID }}</span>
        </article>
        <article class="card stat">
          <span class="stat__label">Scanner ID</span>
          <span class="stat__value tabular">{{ d.profile.scannerID ? d.profile.scannerID : 'Not assigned' }}</span>
        </article>
        <article class="card stat">
          <span class="stat__label">City</span>
          <span class="stat__value">{{ d.profile.city || 'Not set' }}</span>
        </article>
        <article class="card stat">
          <span class="stat__label">Account status</span>
          <span class="status" [class.status--active]="d.profile.isActive">
            <span class="status__dot" aria-hidden="true"></span>{{ d.profile.isActive ? 'Active' : 'Inactive' }}
          </span>
        </article>
      </section>

      <div class="columns">
        <section class="card panel">
          <h2 class="panel__title">Contact details</h2>
          <dl class="details">
            <div><dt>Registered email</dt><dd>{{ d.profile.emailAddress || '—' }}</dd></div>
            <div><dt>Phone</dt><dd class="tabular">{{ (d.profile.phone | phone) || '—' }}</dd></div>
            @if (d.profile.otherPhone) {
              <div><dt>Other phone</dt><dd class="tabular">{{ d.profile.otherPhone | phone }}</dd></div>
            }
            <div><dt>Address</dt><dd>{{ address(d) || '—' }}</dd></div>
          </dl>
        </section>

        <aside class="card panel panel--soft">
          <h2 class="panel__title">Need to change something?</h2>
          <p>Your details are managed by the Dentilligent lab. To update your address, phone number or email,
             contact the lab team and they will update your record.</p>
          <p class="session">Signed in since {{ d.currentSessionStartedAt | date: 'h:mm a' }}.
             For your security you'll be asked to sign in again after a period of inactivity.</p>
        </aside>
      </div>
    }
  `,
  styles: `
    .head { display: flex; justify-content: space-between; align-items: flex-end; gap: 16px; margin-bottom: 22px; flex-wrap: wrap; }
    .head .subtitle { margin: 0; }
    .eyebrow { margin: 0 0 4px; color: var(--accent-600); font-weight: 600; font-size: 14px; }
    .banner { padding: 14px 16px; border-radius: var(--radius); margin-bottom: 20px; font-size: 14px; }
    .banner--warn { background: #fff7e6; border: 1px solid #f5d38a; color: #7a4b00; }
    .grid { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 16px; margin-bottom: 20px; }
    .stat { padding: 18px 20px; display: grid; gap: 6px; }
    .stat__label { font-size: 13px; color: var(--muted); font-weight: 500; }
    .stat__value { font-size: 22px; font-weight: 700; color: var(--brand-900); overflow-wrap: anywhere; }
    .status { display: inline-flex; align-items: center; gap: 8px; font-size: 18px; font-weight: 700; color: #9a3412; }
    .status__dot { width: 10px; height: 10px; border-radius: 50%; background: #ea580c; }
    .status--active { color: var(--success); }
    .status--active .status__dot { background: var(--success); }
    .columns { display: grid; grid-template-columns: 2fr 1fr; gap: 16px; }
    .panel { padding: 22px 24px; }
    .panel--soft { background: var(--surface-2); box-shadow: none; }
    .panel--soft p { color: var(--muted); font-size: 14px; margin: 0 0 12px; }
    .panel__title { font-size: 16px; margin: 0 0 14px; color: var(--brand-900); }
    .session { font-size: 13px !important; }
    .details { margin: 0; display: grid; gap: 0; }
    .details div { display: grid; grid-template-columns: 160px 1fr; gap: 12px; padding: 12px 0; border-top: 1px solid var(--border); }
    .details div:first-child { border-top: 0; padding-top: 0; }
    dt { color: var(--muted); font-size: 14px; }
    dd { margin: 0; font-weight: 500; overflow-wrap: anywhere; }
    .state { padding: 28px; max-width: 560px; }
    .sk { background: linear-gradient(90deg, #e9edf2, #f4f6f9, #e9edf2); background-size: 200% 100%; animation: shimmer 1.2s infinite; border-radius: 12px; }
    .sk--title { height: 64px; max-width: 420px; margin-bottom: 22px; }
    .sk--card { height: 86px; }
    .sk--panel { height: 220px; }
    @keyframes shimmer { to { background-position: -200% 0; } }
    @media (max-width: 960px) { .grid { grid-template-columns: repeat(2, minmax(0, 1fr)); } .columns { grid-template-columns: 1fr; } }
    @media (max-width: 480px) {
      .grid { gap: 10px; } .stat { padding: 14px; } .stat__value { font-size: 18px; }
      .details div { grid-template-columns: 1fr; gap: 2px; }
      .head .btn { width: 100%; }
    }
  `,
})
export class DashboardComponent {
  private readonly clients = inject(ClientService);
  protected readonly data = signal<ClientDashboard | null>(null);
  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly hello = greeting();

  constructor() {
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.error.set(null);
    this.clients.dashboard().subscribe({
      next: (d) => {
        this.data.set(d);
        this.loading.set(false);
      },
      error: (err) => {
        this.error.set(readError(err).message);
        this.loading.set(false);
      },
    });
  }

  protected address(d: ClientDashboard): string {
    return joinParts(d.profile.address, d.profile.area, d.profile.city, d.profile.stateCode);
  }
}

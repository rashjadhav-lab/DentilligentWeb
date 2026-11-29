import { Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../../core/services/auth.service';
import { ToastService } from '../../../core/services/toast.service';
import { readError } from '../../../core/utils/problem';
import { AuthLayoutComponent } from '../../../shared/auth-layout/auth-layout.component';

/** Shown only when several client accounts share the verified email address. */
@Component({
  selector: 'app-account-select',
  imports: [AuthLayoutComponent, RouterLink],
  template: `
    <app-auth-layout>
      <h1 class="title">Choose an account</h1>
      <p class="subtitle">Your email is linked to {{ accounts().length }} accounts. Which one do you want to open?</p>

      @if (accounts().length > 5) {
        <div class="field">
          <label for="filter" class="sr-only">Search accounts</label>
          <input id="filter" type="search" placeholder="Search by name, city or ID"
                 [value]="filter()" (input)="filter.set($any($event.target).value)" />
        </div>
      }

      <ul class="accounts" role="list">
        @for (a of visible(); track a.clientID) {
          <li>
            <button type="button" class="account" (click)="choose(a.clientID)" [disabled]="busy() !== null">
              <span class="account__avatar" aria-hidden="true">{{ (a.name || '?')[0] }}</span>
              <span class="account__body">
                <span class="account__name">{{ a.name || 'Unnamed account' }}</span>
                <span class="account__meta">{{ a.city || 'City not set' }} · Client ID {{ a.clientID }}</span>
              </span>
              @if (busy() === a.clientID) { <span class="spinner spinner--dark" aria-label="Opening"></span> }
              @else { <span class="account__go" aria-hidden="true">›</span> }
            </button>
          </li>
        } @empty {
          <li class="empty">No accounts match "{{ filter() }}".</li>
        }
      </ul>

      @if (error()) {
        <div class="alert alert--error" role="alert">{{ error() }}</div>
      }
      <p class="note"><a routerLink="/login" (click)="auth.cancelLogin()">Cancel and sign in again</a></p>
    </app-auth-layout>
  `,
  styles: `
    .accounts { list-style: none; margin: 0 0 12px; padding: 0; display: grid; gap: 10px; max-height: 420px; overflow-y: auto; }
    .account { width: 100%; display: flex; align-items: center; gap: 14px; padding: 14px; text-align: left;
      border: 1px solid var(--border); border-radius: var(--radius); background: var(--surface); cursor: pointer;
      transition: border-color .15s, box-shadow .15s; font: inherit; color: inherit; }
    .account:hover:not(:disabled) { border-color: var(--brand-600); box-shadow: var(--shadow); }
    .account:focus-visible { outline: none; box-shadow: var(--focus-ring); }
    .account__avatar { width: 40px; height: 40px; border-radius: 10px; background: var(--brand-50); color: var(--brand-700);
      display: grid; place-items: center; font-weight: 700; flex: none; text-transform: uppercase; }
    .account__body { flex: 1; display: grid; gap: 2px; min-width: 0; }
    .account__name { font-weight: 600; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
    .account__meta { font-size: 13px; color: var(--muted); }
    .account__go { font-size: 22px; color: var(--muted); }
    .empty { color: var(--muted); padding: 12px; text-align: center; }
  `,
})
export class AccountSelectComponent {
  protected readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);

  protected readonly filter = signal('');
  protected readonly busy = signal<number | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly accounts = computed(() => this.auth.selection()?.accounts ?? []);
  protected readonly visible = computed(() => {
    const f = this.filter().trim().toLowerCase();
    return f
      ? this.accounts().filter((a) => `${a.name ?? ''} ${a.city ?? ''} ${a.clientID}`.toLowerCase().includes(f))
      : this.accounts();
  });

  protected choose(clientId: number): void {
    this.busy.set(clientId);
    this.error.set(null);
    this.auth.selectAccount(clientId).subscribe({
      next: (r) => {
        this.toast.success(`Welcome${r.client?.name ? ', ' + r.client.name : ''}.`);
        void this.router.navigate(['/dashboard']);
      },
      error: (err) => {
        this.busy.set(null);
        const e = readError(err);
        this.error.set(e.message);
        if (e.code === 'SELECTION_INVALID') {
          this.auth.cancelLogin();
          void this.router.navigate(['/login']);
          this.toast.error(e.message);
        }
      },
    });
  }
}

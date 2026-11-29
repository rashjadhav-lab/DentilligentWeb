import { Component, computed, inject, signal } from '@angular/core';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { filter } from 'rxjs';
import { AuthService } from '../../core/services/auth.service';

/** Layout for signed-in pages: top bar, navigation (collapses to a menu on phones), page outlet. */
@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  template: `
    <a class="skip" href="#main">Skip to content</a>
    <header class="bar">
      <div class="bar__inner">
        <a class="brand" routerLink="/dashboard" aria-label="Dentilligent home">
          <span class="brand__mark" aria-hidden="true">D</span>
          <span class="brand__name">Dentilligent</span>
        </a>

        <nav class="nav" [class.nav--open]="menuOpen()" id="main-nav" aria-label="Main">
          <a routerLink="/dashboard" routerLinkActive="active" ariaCurrentWhenActive="page">Dashboard</a>
          <a routerLink="/profile" routerLinkActive="active" ariaCurrentWhenActive="page">My profile</a>
          @if (auth.isAdmin()) {
            <a routerLink="/admin" routerLinkActive="active" ariaCurrentWhenActive="page">Admin</a>
          }
          <button type="button" class="nav__signout" (click)="auth.logout()">Sign out</button>
        </nav>

        <div class="user">
          <span class="user__avatar" aria-hidden="true">{{ initials() }}</span>
          <span class="user__text">
            <span class="user__name">{{ auth.user()?.name || 'Client' }}</span>
            <span class="user__id">Client ID {{ auth.user()?.clientID }}</span>
          </span>
          <button type="button" class="btn btn--ghost user__signout" (click)="auth.logout()">Sign out</button>
        </div>

        <button type="button" class="menu" (click)="menuOpen.set(!menuOpen())"
                [attr.aria-expanded]="menuOpen()" aria-controls="main-nav" aria-label="Menu">
          <span></span><span></span><span></span>
        </button>
      </div>
    </header>

    <main id="main" class="content" tabindex="-1">
      <router-outlet />
    </main>
  `,
  styles: `
    :host { display: block; min-height: 100dvh; }
    .skip { position: absolute; left: -999px; top: 8px; background: var(--surface); padding: 8px 12px; border-radius: 8px; z-index: 20; }
    .skip:focus { left: 8px; }
    .bar { background: var(--surface); border-bottom: 1px solid var(--border); position: sticky; top: 0; z-index: 10; }
    .bar__inner { max-width: 1160px; margin: 0 auto; padding: 0 24px; height: 64px; display: flex; align-items: center; gap: 28px; }
    .brand { display: flex; align-items: center; gap: 10px; font-weight: 700; font-size: 18px; color: var(--brand-900); text-decoration: none; }
    .brand__mark { width: 34px; height: 34px; border-radius: 9px; background: var(--brand-700); color: #fff; display: grid; place-items: center; }
    .nav { display: flex; gap: 4px; flex: 1; }
    .nav a { padding: 8px 12px; border-radius: 8px; color: var(--muted); font-weight: 500; text-decoration: none; }
    .nav a:hover { background: var(--surface-2); color: var(--text); }
    .nav a.active { color: var(--brand-700); background: var(--brand-50); }
    .nav__signout { display: none; }
    .user { display: flex; align-items: center; gap: 10px; }
    .user__avatar { width: 36px; height: 36px; border-radius: 50%; background: var(--brand-50); color: var(--brand-700);
      display: grid; place-items: center; font-weight: 700; font-size: 14px; }
    .user__text { display: grid; line-height: 1.2; margin-right: 6px; }
    .user__name { font-weight: 600; font-size: 14px; max-width: 200px; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
    .user__id { font-size: 12px; color: var(--muted); }
    .menu { display: none; margin-left: auto; width: 42px; height: 42px; border: 1px solid var(--border); border-radius: 10px;
      background: var(--surface); flex-direction: column; justify-content: center; align-items: center; gap: 4px; cursor: pointer; }
    .menu span { width: 18px; height: 2px; background: var(--text); border-radius: 2px; }
    .content { max-width: 1160px; margin: 0 auto; padding: 28px 24px 48px; outline: none; }

    @media (max-width: 820px) {
      .bar__inner { padding: 0 16px; gap: 12px; }
      .user__text, .user__signout { display: none; }
      .menu { display: flex; }
      .user { margin-left: auto; }
      .menu { margin-left: 0; }
      .nav { display: none; position: absolute; top: 64px; left: 0; right: 0; flex-direction: column; gap: 2px;
        background: var(--surface); border-bottom: 1px solid var(--border); padding: 8px 12px 14px; box-shadow: var(--shadow-lg); }
      .nav--open { display: flex; }
      .nav a, .nav__signout { padding: 12px; font-size: 16px; }
      .nav__signout { display: block; text-align: left; border: 0; background: none; font: inherit; font-size: 16px;
        color: var(--danger); font-weight: 600; cursor: pointer; border-top: 1px solid var(--border); margin-top: 6px; }
      .content { padding: 20px 16px 40px; }
    }
  `,
})
export class ShellComponent {
  protected readonly auth = inject(AuthService);
  protected readonly menuOpen = signal(false);
  protected readonly initials = computed(() =>
    (this.auth.user()?.name ?? 'C')
      .split(/\s+/)
      .filter(Boolean)
      .slice(0, 2)
      .map((w) => w[0]!.toUpperCase())
      .join(''),
  );

  constructor() {
    inject(Router).events.pipe(filter((e) => e instanceof NavigationEnd), takeUntilDestroyed())
      .subscribe(() => this.menuOpen.set(false));
  }
}

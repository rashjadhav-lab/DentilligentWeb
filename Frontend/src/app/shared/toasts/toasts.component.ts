import { Component, inject } from '@angular/core';
import { ToastService } from '../../core/services/toast.service';

@Component({
  selector: 'app-toasts',
  template: `
    <div class="toasts" aria-live="polite" aria-atomic="false">
      @for (t of toast.toasts(); track t.id) {
        <div class="toast toast--{{ t.kind }}" role="status">
          <span class="toast__icon" aria-hidden="true">{{ t.kind === 'success' ? '✓' : t.kind === 'error' ? '!' : 'i' }}</span>
          <span class="toast__text">{{ t.text }}</span>
          <button type="button" class="toast__close" (click)="toast.dismiss(t.id)" aria-label="Dismiss">×</button>
        </div>
      }
    </div>
  `,
  styles: `
    .toasts { position: fixed; top: 76px; right: 16px; left: 16px; display: flex; flex-direction: column;
      align-items: flex-end; gap: 8px; z-index: 1000; pointer-events: none; }
    .toast { pointer-events: auto; display: flex; align-items: center; gap: 10px; max-width: 420px; width: 100%;
      padding: 12px 14px; border-radius: var(--radius); background: var(--surface); box-shadow: var(--shadow-lg);
      border-left: 4px solid var(--info); font-size: 14px; animation: slide-in .2s ease-out; }
    .toast--success { border-left-color: var(--success); }
    .toast--error { border-left-color: var(--danger); }
    .toast__icon { width: 22px; height: 22px; border-radius: 50%; display: grid; place-items: center; flex: none;
      font-size: 13px; font-weight: 700; color: #fff; background: var(--info); }
    .toast--success .toast__icon { background: var(--success); }
    .toast--error .toast__icon { background: var(--danger); }
    .toast__text { flex: 1; color: var(--text); }
    .toast__close { border: 0; background: none; font-size: 20px; line-height: 1; color: var(--muted); cursor: pointer; padding: 0 4px; }
    /* Phones: bottom of the screen, clear of the top bar and the thumb-reach menu. */
    @media (max-width: 600px) { .toasts { top: auto; bottom: 16px; align-items: stretch; } .toast { max-width: none; } }
    @keyframes slide-in { from { opacity: 0; transform: translateY(-6px); } to { opacity: 1; transform: none; } }
  `,
})
export class ToastsComponent {
  protected readonly toast = inject(ToastService);
}

import { Component, ElementRef, effect, input, model, output, viewChildren } from '@angular/core';

/**
 * Six single-digit boxes. Supports typing, backspace, arrow keys and pasting the whole code
 * (including from SMS/email autofill via autocomplete="one-time-code").
 */
@Component({
  selector: 'app-otp-input',
  template: `
    <div class="otp" role="group" [attr.aria-label]="label()">
      @for (i of indexes; track i) {
        <input
          #box
          class="otp__box"
          [class.otp__box--error]="invalid()"
          type="text"
          inputmode="numeric"
          pattern="[0-9]*"
          maxlength="1"
          [attr.autocomplete]="i === 0 ? 'one-time-code' : 'off'"
          [attr.aria-label]="'Digit ' + (i + 1)"
          [disabled]="disabled()"
          [value]="(value()[i] ?? '').trim()"
          (input)="onInput(i, $event)"
          (keydown)="onKeydown(i, $event)"
          (paste)="onPaste(i, $event)"
          (focus)="select($event)"
        />
      }
    </div>
  `,
  styles: `
    .otp { display: grid; grid-template-columns: repeat(6, 1fr); gap: 10px; }
    .otp__box { width: 100%; aspect-ratio: 1 / 1.15; max-height: 64px; text-align: center; font-size: 26px; font-weight: 600;
      border: 1.5px solid var(--border-strong); border-radius: 10px; background: var(--surface); color: var(--text);
      font-variant-numeric: tabular-nums; transition: border-color .15s, box-shadow .15s; padding: 0; }
    .otp__box:focus { outline: none; border-color: var(--brand-600); box-shadow: var(--focus-ring); }
    .otp__box--error { border-color: var(--danger); }
    .otp__box:disabled { background: var(--surface-2); color: var(--muted); }
    @media (max-width: 380px) { .otp { gap: 6px; } .otp__box { font-size: 22px; } }
  `,
})
export class OtpInputComponent {
  readonly value = model('');
  readonly disabled = input(false);
  readonly invalid = input(false);
  readonly label = input('One-time code');
  readonly completed = output<string>();

  protected readonly indexes = [0, 1, 2, 3, 4, 5];
  private readonly boxes = viewChildren<ElementRef<HTMLInputElement>>('box');

  constructor() {
    // When the value is cleared from outside (e.g. after an error), focus the first box.
    effect(() => {
      if (this.value() === '' && !this.disabled()) queueMicrotask(() => this.focus(0));
    });
  }

  focus(i: number): void {
    this.boxes()[Math.max(0, Math.min(5, i))]?.nativeElement.focus();
  }

  protected onInput(i: number, e: Event): void {
    const el = e.target as HTMLInputElement;
    const digits = el.value.replace(/\D/g, '');
    if (digits.length > 1) {
      this.fill(i, digits); // autofill may put the whole code in one box
      return;
    }
    this.setDigit(i, digits);
    el.value = digits;
    if (digits) this.focus(i + 1);
  }

  protected onKeydown(i: number, e: KeyboardEvent): void {
    if (e.key === 'Backspace' && !(e.target as HTMLInputElement).value && i > 0) {
      e.preventDefault();
      this.setDigit(i - 1, '');
      this.focus(i - 1);
    } else if (e.key === 'ArrowLeft') {
      e.preventDefault();
      this.focus(i - 1);
    } else if (e.key === 'ArrowRight') {
      e.preventDefault();
      this.focus(i + 1);
    }
  }

  protected onPaste(i: number, e: ClipboardEvent): void {
    const digits = (e.clipboardData?.getData('text') ?? '').replace(/\D/g, '');
    if (!digits) return;
    e.preventDefault();
    this.fill(i, digits);
  }

  protected select(e: FocusEvent): void {
    (e.target as HTMLInputElement).select();
  }

  private fill(start: number, digits: string): void {
    const chars = this.chars();
    for (let k = 0; k < digits.length && start + k < 6; k++) chars[start + k] = digits[k];
    this.commit(chars);
    this.focus(Math.min(5, start + digits.length));
  }

  private setDigit(i: number, d: string): void {
    const chars = this.chars();
    chars[i] = d;
    this.commit(chars);
  }

  private chars(): string[] {
    const v = this.value();
    return this.indexes.map((k) => v[k] ?? '');
  }

  private commit(chars: string[]): void {
    // Keep positions: fill gaps with a space so later digits stay in their boxes.
    const v = chars.map((c) => c || ' ').join('').trimEnd();
    this.value.set(v);
    if (/^\d{6}$/.test(v)) this.completed.emit(v);
  }
}

import { TestBed } from '@angular/core/testing';
import { OtpInputComponent } from './otp-input.component';

describe('OtpInputComponent', () => {
  const setup = async () => {
    const fixture = TestBed.createComponent(OtpInputComponent);
    await fixture.whenStable();
    const boxes = () => Array.from(fixture.nativeElement.querySelectorAll('input')) as HTMLInputElement[];
    const completed: string[] = [];
    fixture.componentInstance.completed.subscribe((v) => completed.push(v));
    return { fixture, boxes, completed, cmp: fixture.componentInstance };
  };

  it('renders six numeric boxes with one-time-code autofill on the first', async () => {
    const { boxes } = await setup();
    expect(boxes().length).toBe(6);
    expect(boxes()[0].getAttribute('autocomplete')).toBe('one-time-code');
    expect(boxes()[0].getAttribute('inputmode')).toBe('numeric');
  });

  it('pasting a full code fills every box and emits completed', async () => {
    const { fixture, boxes, completed, cmp } = await setup();
    const paste = new Event('paste', { cancelable: true }) as ClipboardEvent;
    Object.defineProperty(paste, 'clipboardData', { value: { getData: () => '48 29 13' } });
    boxes()[0].dispatchEvent(paste);
    await fixture.whenStable();

    expect(cmp.value()).toBe('482913');
    expect(boxes().map((b) => b.value).join('')).toBe('482913');
    expect(completed).toEqual(['482913']);
  });

  it('typing digits one by one emits completed after the sixth', async () => {
    const { fixture, boxes, completed } = await setup();
    for (let i = 0; i < 6; i++) {
      boxes()[i].value = String(i + 1);
      boxes()[i].dispatchEvent(new Event('input'));
      await fixture.whenStable();
    }
    expect(completed).toEqual(['123456']);
  });

  it('ignores letters', async () => {
    const { fixture, boxes, cmp } = await setup();
    boxes()[0].value = 'a';
    boxes()[0].dispatchEvent(new Event('input'));
    await fixture.whenStable();
    expect(cmp.value()).toBe('');
  });

  it('backspace on an empty box clears the previous digit', async () => {
    const { fixture, boxes, cmp } = await setup();
    cmp.value.set('12');
    await fixture.whenStable();
    boxes()[2].dispatchEvent(new KeyboardEvent('keydown', { key: 'Backspace', cancelable: true }));
    await fixture.whenStable();
    expect(cmp.value()).toBe('1');
  });
});

import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { ShellComponent } from './shell.component';
import { AuthService } from '../../core/services/auth.service';

describe('ShellComponent', () => {
  const setup = async (isAdmin: boolean) => {
    TestBed.configureTestingModule({
      imports: [ShellComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    TestBed.inject(AuthService).user.set({ clientID: 1001, name: 'Smile Dental Clinic', emailAddress: 'a@b.io', isAdmin, expiresAt: null });
    const fixture = TestBed.createComponent(ShellComponent);
    await fixture.whenStable();
    return { fixture, el: fixture.nativeElement as HTMLElement };
  };

  it('shows the user and initials, and hides Admin for normal clients', async () => {
    const { el } = await setup(false);
    expect(el.textContent).toContain('Smile Dental Clinic');
    expect(el.textContent).toContain('Client ID 1001');
    expect(el.querySelector('.user__avatar')?.textContent?.trim()).toBe('SD');
    expect(Array.from(el.querySelectorAll('nav a')).map((a) => a.textContent?.trim())).toEqual(['Dashboard', 'My profile']);
  });

  it('shows the Admin link to administrators', async () => {
    const { el } = await setup(true);
    expect(el.textContent).toContain('Admin');
  });

  it('toggles the phone menu', async () => {
    const { fixture, el } = await setup(false);
    const btn = el.querySelector('.menu') as HTMLButtonElement;
    expect(btn.getAttribute('aria-expanded')).toBe('false');
    btn.click();
    await fixture.whenStable();
    expect(btn.getAttribute('aria-expanded')).toBe('true');
    expect(el.querySelector('nav')?.classList.contains('nav--open')).toBe(true);
  });
});

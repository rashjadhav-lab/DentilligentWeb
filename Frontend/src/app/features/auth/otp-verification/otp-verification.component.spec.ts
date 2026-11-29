import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router, provideRouter } from '@angular/router';
import { OtpVerificationComponent } from './otp-verification.component';
import { AuthService } from '../../../core/services/auth.service';

describe('OtpVerificationComponent', () => {
  let http: HttpTestingController;
  let auth: AuthService;

  const setup = async () => {
    sessionStorage.clear();
    TestBed.configureTestingModule({
      imports: [OtpVerificationComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    http = TestBed.inject(HttpTestingController);
    auth = TestBed.inject(AuthService);
    auth.pending.set({ requestId: 'd'.repeat(32), maskedEmail: 'c***@example.com',
      resendAvailableAt: Date.now() + 60_000, expiresAt: Date.now() + 300_000 });
    const fixture = TestBed.createComponent(OtpVerificationComponent);
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    const enter = async (code: string) => {
      const box = el.querySelector('input') as HTMLInputElement;
      const paste = new Event('paste', { cancelable: true }) as ClipboardEvent;
      Object.defineProperty(paste, 'clipboardData', { value: { getData: () => code } });
      box.dispatchEvent(paste);
      await fixture.whenStable();
    };
    return { fixture, el, enter };
  };

  afterEach(() => http.verify());

  it('shows the masked email, expiry countdown and resend countdown', async () => {
    const { el } = await setup();
    expect(el.textContent).toContain('c***@example.com');
    expect(el.textContent).toMatch(/expires in\s+[45]:\d\d/);
    expect(el.textContent).toMatch(/resend in\s+\d+s/);
  });

  it('verifies automatically once six digits are entered, then goes to the dashboard', async () => {
    const { enter } = await setup();
    const nav = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    await enter('123456');
    http.expectOne('/api/auth/verify-otp').flush({ success: true, message: 'Login successful', requiresAccountSelection: false,
      accounts: null, selectionToken: null, expiresAt: null, client: { clientID: 3, name: 'Clinic', emailAddress: 'c@example.com', isAdmin: false } });
    expect(nav).toHaveBeenCalledWith('/dashboard');
  });

  it('goes to the account picker when the email is shared', async () => {
    const { enter } = await setup();
    const nav = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    await enter('123456');
    http.expectOne('/api/auth/verify-otp').flush({ success: true, message: '', client: null, requiresAccountSelection: true,
      accounts: [{ clientID: 1, name: 'A', city: null }, { clientID: 2, name: 'B', city: null }], selectionToken: 't', expiresAt: null });
    expect(nav).toHaveBeenCalledWith(['/login/select-account']);
  });

  it('shows the error and clears the boxes for a wrong code', async () => {
    const { fixture, el, enter } = await setup();
    await enter('000000');
    http.expectOne('/api/auth/verify-otp').flush({ code: 'OTP_INVALID', title: 'The code is incorrect.' }, { status: 400, statusText: 'Bad Request' });
    await fixture.whenStable();
    expect(el.querySelector('.alert')?.textContent).toContain('The code is incorrect.');
    expect(Array.from(el.querySelectorAll('input')).every((i) => (i as HTMLInputElement).value === '')).toBe(true);
  });

  it('disables entry after the code is locked', async () => {
    const { fixture, el, enter } = await setup();
    await enter('000000');
    http.expectOne('/api/auth/verify-otp').flush({ code: 'OTP_LOCKED', title: 'Too many incorrect attempts.' }, { status: 400, statusText: 'Bad Request' });
    await fixture.whenStable();
    expect((el.querySelector('input') as HTMLInputElement).disabled).toBe(true);
  });

  it('resend button appears when the countdown ends and sends a new code', async () => {
    const { fixture, el } = await setup();
    auth.pending.update((p) => ({ ...p!, resendAvailableAt: Date.now() - 1 }));
    await new Promise((r) => setTimeout(r, 1100));
    await fixture.whenStable();
    const btn = Array.from(el.querySelectorAll('button')).find((b) => b.textContent?.includes('send a new code')) as HTMLButtonElement;
    btn.click();
    const req = http.expectOne('/api/auth/resend-otp');
    expect(req.request.body).toEqual({ otpRequestId: 'd'.repeat(32) });
    req.flush({ success: true, message: '', otpRequestId: 'e'.repeat(32), resendAfterSeconds: 60, expiresInSeconds: 300 });
    expect(auth.pending()?.requestId).toBe('e'.repeat(32));
  });
});

import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router, provideRouter } from '@angular/router';
import { LoginComponent } from './login.component';

describe('LoginComponent', () => {
  let http: HttpTestingController;

  const setup = async () => {
    sessionStorage.clear();
    TestBed.configureTestingModule({
      imports: [LoginComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(LoginComponent);
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    const input = el.querySelector('input#email') as HTMLInputElement;
    const submit = async (value: string) => {
      input.value = value;
      input.dispatchEvent(new Event('input'));
      (el.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
      await fixture.whenStable();
    };
    return { fixture, el, submit };
  };

  afterEach(() => http.verify());

  it('shows a validation message and sends nothing for an invalid email', async () => {
    const { el, submit } = await setup();
    await submit('not-an-email');
    expect(el.textContent).toContain('Enter a valid email address');
    http.expectNone('/api/auth/send-otp');
  });

  it('asks for an email when empty', async () => {
    const { el, submit } = await setup();
    await submit('');
    expect(el.textContent).toContain('Enter your email address');
  });

  it('sends the code and moves to the verification page', async () => {
    const { submit } = await setup();
    const nav = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    await submit('client@example.com');
    http.expectOne('/api/auth/send-otp').flush({ success: true, message: '', otpRequestId: 'c'.repeat(32), resendAfterSeconds: 60, expiresInSeconds: 300 });
    expect(nav).toHaveBeenCalledWith(['/login/verify']);
  });

  it('shows the server message when throttled', async () => {
    const { fixture, el, submit } = await setup();
    await submit('client@example.com');
    http.expectOne('/api/auth/send-otp').flush(
      { code: 'OTP_THROTTLED', title: 'Please wait 42 seconds before requesting another code.', retryAfterSeconds: 42 },
      { status: 429, statusText: 'Too Many Requests' });
    await fixture.whenStable();
    expect(el.querySelector('.alert')?.textContent).toContain('Please wait 42 seconds');
  });
});

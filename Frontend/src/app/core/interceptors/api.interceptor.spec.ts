import { TestBed } from '@angular/core/testing';
import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { apiInterceptor } from './api.interceptor';
import { AuthService } from '../services/auth.service';

describe('apiInterceptor', () => {
  let http: HttpClient;
  let ctrl: HttpTestingController;
  let auth: AuthService;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors([apiInterceptor])), provideHttpClientTesting(), provideRouter([])],
    });
    http = TestBed.inject(HttpClient);
    ctrl = TestBed.inject(HttpTestingController);
    auth = TestBed.inject(AuthService);
  });

  afterEach(() => ctrl.verify());

  it('sends cookies with every request', () => {
    http.get('/api/client/profile').subscribe();
    expect(ctrl.expectOne('/api/client/profile').request.withCredentials).toBe(true);
    ctrl.match(() => true).forEach((r) => r.flush({}));
  });

  it('ends the session on 401 from a normal API call', () => {
    const spy = vi.spyOn(auth, 'handleSessionEnded').mockResolvedValue();
    http.get('/api/client/profile').subscribe({ error: () => undefined });
    ctrl.expectOne('/api/client/profile').flush({}, { status: 401, statusText: 'Unauthorized' });
    expect(spy).toHaveBeenCalled();
  });

  it('does not treat the start-up /me probe as an expired session', () => {
    const spy = vi.spyOn(auth, 'handleSessionEnded').mockResolvedValue();
    http.get('/api/auth/me').subscribe({ error: () => undefined });
    ctrl.expectOne('/api/auth/me').flush({}, { status: 401, statusText: 'Unauthorized' });
    expect(spy).not.toHaveBeenCalled();
  });

  it('refreshes a stale XSRF token and retries once', () => {
    let result: unknown;
    http.post('/api/auth/logout', {}).subscribe((r) => (result = r));
    ctrl.expectOne('/api/auth/logout').flush({ code: 'CSRF_INVALID' }, { status: 400, statusText: 'Bad Request' });
    ctrl.expectOne('/api/auth/csrf').flush(null);
    const retry = ctrl.expectOne('/api/auth/logout');
    expect(retry.request.headers.get('X-Retry')).toBe('1');
    retry.flush({ ok: true });
    expect(result).toEqual({ ok: true });
  });
});

import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { DashboardComponent } from './dashboard.component';
import { ClientDashboard } from '../../core/models/api.models';

const sample = (overrides: Partial<ClientDashboard['profile']> = {}): ClientDashboard => ({
  profile: { clientID: 1001, name: 'Smile Clinic', emailAddress: 'clinic@example.com', phone: 9800000001,
    otherPhone: null, address: '1 Test Road', area: 'Kothrud', city: 'Pune', stateCode: 'MH', scannerID: 11,
    isActive: true, isAdmin: false, ...overrides },
  lastSignInAt: '2026-11-28T09:30:00Z',
  currentSessionStartedAt: '2026-11-29T10:00:00Z',
  currentSessionEndsAt: '2026-11-29T18:00:00Z',
});

describe('DashboardComponent', () => {
  let http: HttpTestingController;

  const setup = async () => {
    TestBed.configureTestingModule({
      imports: [DashboardComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(DashboardComponent);
    await fixture.whenStable();
    return { fixture, el: fixture.nativeElement as HTMLElement };
  };

  afterEach(() => http.verify());

  it('shows a loading state, then every required field', async () => {
    const { fixture, el } = await setup();
    expect(el.querySelector('[aria-busy="true"]')).not.toBeNull();

    http.expectOne('/api/client/dashboard').flush(sample());
    await fixture.whenStable();
    const text = el.textContent!;
    for (const expected of ['Smile Clinic', '1001', 'clinic@example.com', '98000 00001',
      '1 Test Road, Kothrud, Pune, MH', 'Pune', '11', 'Active', 'Last sign-in']) {
      expect(text).toContain(expected);
    }
  });

  it('warns inactive clients', async () => {
    const { fixture, el } = await setup();
    http.expectOne('/api/client/dashboard').flush(sample({ isActive: false }));
    await fixture.whenStable();
    expect(el.querySelector('.banner--warn')?.textContent).toContain('inactive');
    expect(el.textContent).toContain('Inactive');
  });

  it('handles missing optional data gracefully', async () => {
    const { fixture, el } = await setup();
    http.expectOne('/api/client/dashboard').flush({ ...sample({ scannerID: 0, city: null, phone: null }), lastSignInAt: null });
    await fixture.whenStable();
    expect(el.textContent).toContain('Not assigned');
    expect(el.textContent).toContain('Not set');
    expect(el.textContent).toContain('First sign-in');
  });

  it('shows an error with a retry button that reloads', async () => {
    const { fixture, el } = await setup();
    http.expectOne('/api/client/dashboard').flush({}, { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();
    expect(el.textContent).toContain("couldn't load");
    (Array.from(el.querySelectorAll('button')).find((b) => b.textContent?.includes('Try again')) as HTMLButtonElement).click();
    http.expectOne('/api/client/dashboard').flush(sample());
    await fixture.whenStable();
    expect(el.textContent).toContain('Smile Clinic');
  });
});

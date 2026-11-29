import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ProfileComponent } from './profile.component';

describe('ProfileComponent', () => {
  it('shows all profile sections read-only', async () => {
    TestBed.configureTestingModule({ imports: [ProfileComponent], providers: [provideHttpClient(), provideHttpClientTesting()] });
    const http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(ProfileComponent);
    await fixture.whenStable();

    http.expectOne('/api/client/profile').flush({ clientID: 1003, name: 'Portal Admin', emailAddress: 'admin@example.com',
      phone: 919800000003, otherPhone: '022 2604 0676', address: 'Line 1\nLine 2', area: 'Andheri', city: 'Mumbai',
      stateCode: 'MH', scannerID: null, isActive: true, isAdmin: true });
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;

    for (const t of ['Account', 'Contact', 'Address', 'Lab', 'Portal Admin', '1003', '+91 98000 00003', 'Andheri', 'Mumbai', 'Administrator', 'Not assigned']) {
      expect(el.textContent).toContain(t);
    }
    expect(el.querySelector('input, textarea, select')).toBeNull(); // nothing editable
    http.verify();
  });
});

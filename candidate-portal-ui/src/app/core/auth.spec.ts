import { HttpClient } from '@angular/common/http';
import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { environment } from '../../environments/environment';
import { testProviders, text } from '../testing';
import { AuthService } from './auth.service';

describe('Administrator access', () => {
  let http: HttpTestingController;
  let auth: AuthService;

  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({ providers: testProviders });
    http = TestBed.inject(HttpTestingController);
    auth = TestBed.inject(AuthService);
  });

  function signIn(minutes = 60): void {
    auth.signIn('admin', 'secret').subscribe();
    http.expectOne(`${environment.apiUrl}/auth/login`).flush({
      accessToken: 'token-1',
      username: 'admin',
      expiresAt: new Date(Date.now() + minutes * 60_000).toISOString(),
    });
  }

  it.each(['/candidates', '/candidates/CAND-0001', '/dashboard', '/activity'])(
    'sends visitors from %s to the sign-in page',
    async (path) => {
      const harness = await RouterTestingHarness.create(path);

      expect(TestBed.inject(Router).url).toBe(`/login?returnUrl=${encodeURIComponent(path)}`);
      expect(text(harness.routeNativeElement!)).toContain(
        'Sign in to view the candidate directory',
      );
    },
  );

  it('sends the token to the API only', () => {
    signIn();
    const client = TestBed.inject(HttpClient);
    client.get(`${environment.apiUrl}/candidates`).subscribe();
    client.get('https://other.example/data').subscribe();

    const api = http.expectOne(`${environment.apiUrl}/candidates`);
    expect(api.request.headers.get('Authorization')).toBe('Bearer token-1');
    expect(http.expectOne('https://other.example/data').request.headers.has('Authorization')).toBe(
      false,
    );
  });

  it('treats an expired token as signed out', () => {
    signIn(-1);
    expect(auth.token()).toBeNull();
  });

  it('signs out when the API rejects the token', async () => {
    signIn();
    await RouterTestingHarness.create('/register');
    TestBed.inject(HttpClient)
      .get(`${environment.apiUrl}/candidates`)
      .subscribe({ error: () => undefined });
    http
      .expectOne(`${environment.apiUrl}/candidates`)
      .flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(auth.isSignedIn()).toBe(false);
    await vi.waitFor(() => expect(TestBed.inject(Router).url).toContain('/login'));
  });
});

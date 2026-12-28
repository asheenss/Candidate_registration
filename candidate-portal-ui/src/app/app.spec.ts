import { HttpTestingController } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { environment } from '../environments/environment';
import { App } from './app';
import { AuthService } from './core/auth.service';
import { button, testProviders, text } from './testing';

describe('App', () => {
  let fixture: ComponentFixture<App>;
  let page: HTMLElement;

  beforeEach(async () => {
    sessionStorage.clear();
    TestBed.configureTestingModule({ imports: [App], providers: testProviders });
    fixture = TestBed.createComponent(App);
    page = fixture.nativeElement;
    await fixture.whenStable();
  });

  const navigation = () => Array.from(page.querySelectorAll<HTMLElement>('nav a')).map(text);

  async function mobileMenu(): Promise<string[]> {
    page.querySelector<HTMLElement>('.menu-button')!.click();
    await fixture.whenStable();
    return Array.from(document.querySelectorAll<HTMLElement>('.mat-mdc-menu-item')).map(text);
  }

  async function signIn(): Promise<void> {
    TestBed.inject(AuthService).signIn('admin', 'secret').subscribe();
    TestBed.inject(HttpTestingController)
      .expectOne(`${environment.apiUrl}/auth/login`)
      .flush({
        accessToken: 'token-1',
        username: 'admin',
        expiresAt: new Date(Date.now() + 3_600_000).toISOString(),
      });
    await fixture.whenStable();
  }

  it('shows the public only the registration link', async () => {
    expect(text(page.querySelector<HTMLElement>('.logo')!)).toContain('Candidate Portal');
    expect(navigation()).toEqual(['Candidate Registration']);
    expect(await mobileMenu()).toEqual(['Candidate Registration', 'Sign in']);
  });

  it('shows the administrator pages after signing in, and hides them after signing out', async () => {
    await signIn();
    expect(navigation()).toEqual([
      'Candidate Registration',
      'Candidate Directory',
      'Dashboard',
      'Activity Log',
    ]);

    button(page, 'Sign out').click();
    const logout = TestBed.inject(HttpTestingController).expectOne(
      `${environment.apiUrl}/auth/logout`,
    );
    expect(logout.request.headers.get('Authorization')).toBe('Bearer token-1');
    logout.flush(null, { status: 401, statusText: 'Unauthorized' }); // Must not lead to the sign-in page.
    await fixture.whenStable();
    expect(navigation()).toEqual(['Candidate Registration']);
    expect(TestBed.inject(Router).url).not.toContain('login');
  });

  it('switches between light and dark mode', async () => {
    const toggle = page.querySelector<HTMLElement>('.theme')!;
    expect(toggle.getAttribute('aria-label')).toBe('Switch to dark mode');

    toggle.click();
    await fixture.whenStable();
    expect(toggle.getAttribute('aria-label')).toBe('Switch to light mode');
    expect(document.documentElement.dataset['theme']).toBe('dark');

    toggle.click();
    expect(document.documentElement.dataset['theme']).toBeUndefined();
  });

  it('shows the administrator pages in the mobile menu after signing in', async () => {
    await signIn();
    expect(await mobileMenu()).toEqual([
      'Candidate Registration',
      'Candidate Directory',
      'Dashboard',
      'Activity Log',
      'Sign out',
    ]);
  });
});

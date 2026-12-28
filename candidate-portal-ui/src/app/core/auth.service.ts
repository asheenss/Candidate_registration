import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { environment } from '../../environments/environment';

interface Session {
  accessToken: string;
  expiresAt: string;
  username: string;
}

const STORAGE_KEY = 'candidate-portal.session';

/** Keeps the administrator signed in until the token expires or the browser tab closes. */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly session = signal<Session | null>(readSession());

  readonly isSignedIn = computed(() => this.session() !== null);

  /** The current token, or null when signed out or expired. */
  token(): string | null {
    const session = this.session();
    return session && isCurrent(session) ? session.accessToken : null;
  }

  signIn(username: string, password: string): Observable<Session> {
    return this.http.post<Session>(`${environment.apiUrl}/auth/login`, { username, password }).pipe(
      tap((session) => {
        sessionStorage.setItem(STORAGE_KEY, JSON.stringify(session));
        this.session.set(session);
      }),
    );
  }

  /** Signs out at the user's request, and notes that in the activity log. */
  signOut(): void {
    if (this.token()) {
      // Signing out must also work when the server cannot be reached.
      this.http
        .post(`${environment.apiUrl}/auth/logout`, null)
        .subscribe({ error: () => undefined });
    }
    this.clear();
  }

  /** Forgets a session that is no longer valid. */
  clear(): void {
    sessionStorage.removeItem(STORAGE_KEY);
    this.session.set(null);
  }
}

function isCurrent(session: Session): boolean {
  return Date.parse(session.expiresAt) > Date.now();
}

function readSession(): Session | null {
  try {
    const session = JSON.parse(sessionStorage.getItem(STORAGE_KEY) ?? 'null') as Session | null;
    return session && isCurrent(session) ? session : null;
  } catch {
    return null;
  }
}

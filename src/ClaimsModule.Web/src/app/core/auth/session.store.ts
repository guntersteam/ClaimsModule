import { computed, inject, Injectable, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, tap } from 'rxjs';
import { AuthApi } from '../api/auth-api.service';
import { MockLoginResponse, MockUser } from '../api/api.models';
import { ReferenceDataApi } from '../api/reference-data-api.service';

export interface Session {
  token: string;
  expiresAt: string;
  user: MockUser;
}

const STORAGE_KEY = 'claims.session';

/**
 * The signed-in user and their JWT ([T] §3.7.4 mock auth, decision Q-33). Kept in sessionStorage so a reload keeps the
 * session but it ends with the browser tab. The token is short-lived; expiry signs the user out.
 */
@Injectable({ providedIn: 'root' })
export class SessionStore {
  private readonly authApi = inject(AuthApi);
  private readonly referenceData = inject(ReferenceDataApi);
  private readonly router = inject(Router);
  private readonly state = signal<Session | null>(this.restore());
  private expiryTimer: ReturnType<typeof setTimeout> | undefined;

  readonly session = this.state.asReadonly();
  readonly user = computed(() => this.state()?.user ?? null);
  readonly isAuthenticated = computed(() => this.state() !== null);

  constructor() {
    this.scheduleExpiry(this.state());
  }

  token(): string | null {
    const session = this.state();
    return session && !isExpired(session) ? session.token : null;
  }

  /** Signs in (or switches to) a mock user. */
  login(username: string): Observable<MockLoginResponse> {
    return this.authApi.login(username).pipe(
      tap((response) => this.start({ token: response.accessToken, expiresAt: response.expiresAt, user: response.user })),
    );
  }

  logout(reason: 'signed-out' | 'expired' = 'signed-out'): void {
    const returnUrl = reason === 'expired' ? this.router.url : undefined;
    this.clear();
    void this.router.navigate(['/login'], {
      queryParams: { reason: reason === 'expired' ? 'expired' : null, returnUrl: returnUrl && returnUrl !== '/login' ? returnUrl : null },
    });
  }

  /** True when a stored session exists but its token is past its expiry. */
  hasExpiredSession(): boolean {
    const session = this.state();
    return session !== null && isExpired(session);
  }

  private start(session: Session): void {
    this.referenceData.clearCache();
    this.state.set(session);
    sessionStorage.setItem(STORAGE_KEY, JSON.stringify(session));
    this.scheduleExpiry(session);
  }

  private clear(): void {
    clearTimeout(this.expiryTimer);
    this.referenceData.clearCache();
    this.state.set(null);
    sessionStorage.removeItem(STORAGE_KEY);
  }

  private scheduleExpiry(session: Session | null): void {
    clearTimeout(this.expiryTimer);
    if (!session) {
      return;
    }
    const remaining = new Date(session.expiresAt).getTime() - Date.now();
    // setTimeout overflows above ~24.8 days; tokens live for minutes, so cap defensively.
    this.expiryTimer = setTimeout(() => this.logout('expired'), Math.min(Math.max(remaining, 0), 2_147_000_000));
  }

  private restore(): Session | null {
    try {
      const raw = sessionStorage.getItem(STORAGE_KEY);
      if (!raw) {
        return null;
      }
      const session = JSON.parse(raw) as Session;
      return session?.token && session.user ? session : null;
    } catch {
      return null;
    }
  }
}

function isExpired(session: Session): boolean {
  return new Date(session.expiresAt).getTime() <= Date.now();
}

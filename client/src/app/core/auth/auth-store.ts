import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom, Observable, catchError, finalize, map, of, shareReplay, tap } from 'rxjs';
import { AuthApi } from '../api/auth-api';
import { readClaims } from './token-claims';

@Injectable({ providedIn: 'root' })
export class AuthStore {
  private readonly authApi = inject(AuthApi);
  private readonly token = signal<string | null>(null);
  private refreshInFlight: Observable<string> | null = null;

  readonly accessToken = this.token.asReadonly();
  readonly isLoggedIn = computed(() => this.token() !== null);
  readonly claims = computed(() => readClaims(this.token()));
  readonly role = computed(() => this.claims()?.role ?? null);
  readonly mustChangePassword = computed(() => this.claims()?.mustChangePassword === 'true');

  setToken(token: string): void {
    this.token.set(token);
  }

  clear(): void {
    this.token.set(null);
  }

  restoreSession(): Observable<void> {
    return this.authApi.refresh().pipe(
      tap((response) => this.setToken(response.accessToken)),
      map(() => undefined),
      catchError(() => {
        this.clear();
        return of(undefined);
      }),
    );
  }

  logout(): Observable<void> {
    return this.authApi.logout().pipe(
      catchError(() => of(undefined)),
      tap(() => this.clear()),
    );
  }

  refreshAccessToken(): Observable<string> {
    this.refreshInFlight ??= this.authApi.refresh().pipe(
      map((response) => response.accessToken),
      tap((token) => this.setToken(token)),
      finalize(() => (this.refreshInFlight = null)),
      shareReplay(1),
    );
    return this.refreshInFlight;
  }

  // For connections that stay open: the access token lives 15 minutes, a lesson lives longer.
  async freshAccessToken(): Promise<string> {
    const expires = (this.claims() as { exp?: number } | null)?.exp ?? 0;
    return expires * 1000 > Date.now() + 5000 ? this.accessToken()! : firstValueFrom(this.refreshAccessToken());
  }
}

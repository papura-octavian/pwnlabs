import { Injectable, computed, inject, signal } from '@angular/core';
import { Observable, catchError, map, of, tap } from 'rxjs';
import { AuthApi } from '../api/auth-api';

@Injectable({ providedIn: 'root' })
export class AuthStore {
  private readonly authApi = inject(AuthApi);
  private readonly token = signal<string | null>(null);

  readonly accessToken = this.token.asReadonly();
  readonly isLoggedIn = computed(() => this.token() !== null);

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
}

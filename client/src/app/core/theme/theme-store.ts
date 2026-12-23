import { DOCUMENT, Injectable, computed, effect, inject, signal, untracked } from '@angular/core';
import { EMPTY, Observable, catchError, of, tap } from 'rxjs';
import { UsersApi } from '../api/users-api';
import { AuthStore } from '../auth/auth-store';
import { DARK, LIGHT, Theme, cssVariables, isDark, isTheme } from './theme-colors';

// Also read by the inline script in index.html, which applies the colours before Angular starts.
export const THEME_STORAGE_KEY = 'pwnlabs-theme';

// The theme belongs to the account. The browser keeps a copy, also after signing out, so the page opens in the right colours.
@Injectable({ providedIn: 'root' })
export class ThemeStore {
  private readonly document = inject(DOCUMENT);
  private readonly authStore = inject(AuthStore);
  private readonly usersApi = inject(UsersApi);

  private readonly saved = signal<Theme>(this.fromBrowser() ?? this.fromDevice());
  private readonly tried = signal<Theme | null>(null);

  // What the page shows: the saved theme, or the one being tried.
  readonly theme = computed(() => this.tried() ?? this.saved());

  // An account that still has the generated password may not load anything yet.
  private readonly account = computed(() => (this.authStore.mustChangePassword() ? null : (this.authStore.claims()?.sub ?? null)));

  constructor() {
    this.apply(this.theme());
    effect(() => {
      const account = this.account();
      untracked(() => this.follow(account));
    });
  }

  // Shows a theme without keeping it.
  preview(theme: Theme): void {
    this.tried.set({ background: theme.background, accent: theme.accent, text: theme.text, glow: theme.glow });
    this.apply(this.theme());
  }

  cancelPreview(): void {
    this.tried.set(null);
    this.apply(this.theme());
  }

  // Keeps what the page shows now.
  save(): Observable<void> {
    const theme = this.theme();
    const request = this.account() ? this.usersApi.saveTheme(theme) : of(undefined);
    return request.pipe(tap(() => {
      this.keep(theme, !!this.account());
      this.tried.set(null);
    }));
  }

  private follow(account: string | null): void {
    if (account) {
      this.usersApi.getTheme().pipe(catchError(() => EMPTY)).subscribe((theme) => {
        if (this.account() !== account) {
          return;
        }
        if (isTheme(theme)) {
          this.keep(theme, true);
        } else if (this.keptFromAccount()) {
          // This account never picked a theme, so the one in the browser is of somebody who used it before.
          localStorage.removeItem(THEME_STORAGE_KEY);
          this.saved.set(this.fromDevice());
        }
        this.apply(this.theme());
      });
    } else {
      this.cancelPreview();
    }
  }

  private keep(theme: Theme, fromAccount: boolean): void {
    this.saved.set(theme);
    localStorage.setItem(THEME_STORAGE_KEY, JSON.stringify({ theme, scheme: scheme(theme), css: cssVariables(theme), fromAccount }));
  }

  private keptFromAccount(): boolean {
    try {
      return JSON.parse(localStorage.getItem(THEME_STORAGE_KEY) ?? 'null')?.fromAccount === true;
    } catch {
      return false;
    }
  }

  private fromBrowser(): Theme | null {
    const stored = localStorage.getItem(THEME_STORAGE_KEY);
    // Before there were themes, the browser kept only one of these words.
    if (stored === 'dark' || stored === 'light') {
      return stored === 'dark' ? DARK : LIGHT;
    }
    try {
      const theme = JSON.parse(stored ?? 'null')?.theme;
      return isTheme(theme) ? theme : null;
    } catch {
      return null;
    }
  }

  private fromDevice(): Theme {
    return this.document.defaultView?.matchMedia?.('(prefers-color-scheme: light)').matches ? LIGHT : DARK;
  }

  private apply(theme: Theme): void {
    const root = this.document.documentElement;
    root.dataset['theme'] = scheme(theme);
    for (const [name, value] of Object.entries(cssVariables(theme))) {
      root.style.setProperty(name, value);
    }
  }
}

function scheme(theme: Theme): 'dark' | 'light' {
  return isDark(theme) ? 'dark' : 'light';
}

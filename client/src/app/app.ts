import { Component, inject, signal } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { RouterOutlet, RouterLink, RouterLinkActive, Router } from '@angular/router';
import { of, switchMap } from 'rxjs';
import { AuthStore } from './core/auth/auth-store';
import { ThemeStore } from './core/theme/theme-store';
import { UsersApi } from './core/api/users-api';
import { Icon } from './shared/icon/icon';

const SIDEBAR_STORAGE_KEY = 'pwnlabs-sidebar';

@Component({
  imports: [RouterOutlet, RouterLink, RouterLinkActive, Icon],
  selector: 'app-root',
  styleUrl: './app.scss',
  templateUrl: './app.html',
})
export class App {
  protected readonly authStore = inject(AuthStore);
  protected readonly themeStore = inject(ThemeStore);
  private readonly usersApi = inject(UsersApi);
  private readonly router = inject(Router);

  protected readonly collapsed = signal(this.initialCollapsed());

  // Ask for the user's name every time the user logs in; null while logged out.
  protected readonly currentUser = toSignal(
    toObservable(this.authStore.isLoggedIn).pipe(
      switchMap((loggedIn) => (loggedIn ? this.usersApi.getMe() : of(null))),
    ),
    { initialValue: null },
  );

  protected toggleSidebar(): void {
    this.collapsed.update((value) => !value);
    localStorage.setItem(SIDEBAR_STORAGE_KEY, this.collapsed() ? 'collapsed' : 'expanded');
  }

  protected logout(): void {
    this.authStore.logout().subscribe(() => this.router.navigate(['/login']));
  }

  // A saved choice wins; on a narrow screen the sidebar starts collapsed.
  private initialCollapsed(): boolean {
    const saved = localStorage.getItem(SIDEBAR_STORAGE_KEY);
    return saved ? saved === 'collapsed' : window.innerWidth < 720;
  }
}

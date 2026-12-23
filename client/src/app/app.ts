import { Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRouteSnapshot, RouterOutlet, RouterLink, RouterLinkActive, Router, RoutesRecognized } from '@angular/router';
import { filter, map } from 'rxjs';
import { AuthStore } from './core/auth/auth-store';
import { ThemeStore } from './core/theme/theme-store';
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
  private readonly router = inject(Router);

  // Pages that fill the whole tab, such as Kali, have no sidebar. Their route says so.
  protected readonly bare = toSignal(
    this.router.events.pipe(
      filter((event) => event instanceof RoutesRecognized),
      map((event) => {
        let route: ActivatedRouteSnapshot = event.state.root;
        while (route.firstChild) {
          route = route.firstChild;
        }
        return route.data['bare'] === true;
      }),
    ),
    { initialValue: false },
  );

  protected readonly collapsed = signal(this.initialCollapsed());

  protected readonly userName = computed(() => {
    const claims = this.authStore.claims();
    return claims?.fullName ?? claims?.username ?? '';
  });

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

import { Component, ElementRef, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRouteSnapshot, RouterOutlet, RouterLink, RouterLinkActive, Router, RoutesRecognized } from '@angular/router';
import { filter, map } from 'rxjs';
import { AuthStore } from './core/auth/auth-store';
import { ThemeStore } from './core/theme/theme-store';
import { Places } from './core/places';
import { Appearance } from './shared/appearance/appearance';
import { Icon } from './shared/icon/icon';
import { TeacherMessages } from './shared/teacher-messages/teacher-messages';

const SIDEBAR_STORAGE_KEY = 'pwnlabs-sidebar';

@Component({
  imports: [RouterOutlet, RouterLink, RouterLinkActive, Icon, Appearance, TeacherMessages],
  selector: 'app-root',
  styleUrl: './app.scss',
  templateUrl: './app.html',
})
export class App {
  protected readonly authStore = inject(AuthStore);
  private readonly themeStore = inject(ThemeStore);
  protected readonly places = inject(Places);
  private readonly router = inject(Router);
  private readonly element = inject<ElementRef<HTMLElement>>(ElementRef);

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

  protected readonly appearanceOpen = signal(false);

  protected readonly userName = computed(() => {
    const claims = this.authStore.claims();
    return claims?.fullName ?? claims?.username ?? '';
  });

  protected toggleSidebar(): void {
    this.collapsed.update((value) => !value);
    localStorage.setItem(SIDEBAR_STORAGE_KEY, this.collapsed() ? 'collapsed' : 'expanded');
  }

  protected toggleAppearance(): void {
    if (this.appearanceOpen()) {
      this.closeAppearance();
    } else {
      this.appearanceOpen.set(true);
    }
  }

  // Colours that were tried but not saved go away with the panel.
  protected closeAppearance(): void {
    this.themeStore.cancelPreview();
    this.appearanceOpen.set(false);
    this.element.nativeElement.querySelector<HTMLElement>('[title="Appearance"]')?.focus();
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

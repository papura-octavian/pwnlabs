import { Component, ElementRef, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRouteSnapshot, NavigationStart, RouterOutlet, RouterLink, Router, RoutesRecognized } from '@angular/router';
import { filter, map } from 'rxjs';
import { AuthStore } from './core/auth/auth-store';
import { ThemeStore } from './core/theme/theme-store';
import { GUIDE } from './core/guide-link';
import { Places } from './core/places';
import { RunningLabs } from './core/running-labs';
import { Appearance } from './shared/appearance/appearance';
import { TeacherMessages } from './shared/teacher-messages/teacher-messages';

const SECTIONS = {
  Teacher: [
    { path: '/sessions', name: 'Sessions' },
    { path: '/groups', name: 'Groups' },
    { path: '/rooms', name: 'Rooms' },
    { path: '/store', name: 'Store' },
    { path: '/labs', name: 'My labs' },
    { path: '/server', name: 'Server' },
    { path: GUIDE, name: 'Guide' },
  ],
  Student: [
    { path: '/my-sessions', name: 'Sessions' },
    { path: '/labs', name: 'My labs' },
  ],
};

@Component({
  imports: [RouterOutlet, RouterLink, Appearance, TeacherMessages],
  selector: 'app-root',
  styleUrl: './app.scss',
  templateUrl: './app.html',
  host: { '(document:pointerdown)': 'onPointerDown($event)' },
})
export class App {
  protected readonly authStore = inject(AuthStore);
  private readonly themeStore = inject(ThemeStore);
  protected readonly places = inject(Places);
  protected readonly runningLabs = inject(RunningLabs);
  private readonly router = inject(Router);
  private readonly element = inject<ElementRef<HTMLElement>>(ElementRef);

  // Pages that fill the whole tab, such as Kali or the sign-in, have no bar at the top. Their route says so.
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

  protected readonly sections = computed(() => {
    const role = this.authStore.role();
    // Parsed, because a link takes a text for a path only: it would also escape the ? of /store?q=web.
    return (role ? SECTIONS[role] : []).map((item) => ({ ...item, link: this.router.parseUrl(this.places.link(item.path)) }));
  });
  protected readonly appearanceOpen = signal(false);
  protected readonly menuOpen = signal(false);
  protected readonly siteMenuOpen = signal(false);

  protected readonly userName = computed(() => {
    const claims = this.authStore.claims();
    return claims?.fullName ?? claims?.username ?? '';
  });

  constructor() {
    this.runningLabs.start();
    this.router.events.subscribe((event) => {
      if (event instanceof NavigationStart) {
        this.menuOpen.set(false);
        this.siteMenuOpen.set(false);
      }
    });
  }

  protected toggleAppearance(): void {
    this.siteMenuOpen.set(false);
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
    this.focus('.appearance-btn');
  }

  protected closeMenu(): void {
    this.menuOpen.set(false);
    this.focus('.account .name');
  }

  protected closeSiteMenu(): void {
    if (this.siteMenuOpen()) {
      this.siteMenuOpen.set(false);
      this.focus('.site-menu-btn');
    }
  }

  // A press anywhere else closes the menus.
  protected onPointerDown(event: Event): void {
    if (this.menuOpen() && !(event.target as Element).closest?.('.account')) {
      this.menuOpen.set(false);
    }
    if (this.siteMenuOpen() && !(event.target as Element).closest?.('.top-bar')) {
      this.siteMenuOpen.set(false);
    }
  }

  protected logout(): void {
    this.menuOpen.set(false);
    this.authStore.logout().subscribe(() => this.router.navigate(['/login']));
  }

  private focus(selector: string): void {
    this.element.nativeElement.querySelector<HTMLElement>(selector)?.focus();
  }
}

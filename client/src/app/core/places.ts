import { Injectable, effect, inject, signal, untracked } from '@angular/core';
import { NavigationEnd, NavigationStart, Router } from '@angular/router';
import { AuthStore } from './auth/auth-store';
import { GUIDE, guideLink } from './guide-link';

// A page that loads its data after it opens is not tall enough at once, so the scroll waits for it.
const SCROLL_WAIT_MS = 2000;

/**
 * Remembers where the user was in each section of the site and how far down each page, until they
 * log out. So going to My labs and back to Sessions opens the same room again, not the list.
 */
@Injectable({ providedIn: 'root' })
export class Places {
  private readonly router = inject(Router);
  private readonly url = signal('');
  private readonly last = signal<Record<string, string>>({});
  // The last address of each page, with what stood after its "?".
  private readonly addresses = new Map<string, string>();
  private readonly scrolls = new Map<string, number>();
  private waiting = 0;

  constructor() {
    this.router.events.subscribe((event) => {
      if (event instanceof NavigationStart) {
        this.scrolls.set(this.url(), window.scrollY);
      } else if (event instanceof NavigationEnd) {
        const url = event.urlAfterRedirects;
        const samePage = pathOf(url) === pathOf(this.url());
        this.url.set(url);
        this.last.update((last) => ({ ...last, [sectionOf(url)]: url }));
        this.addresses.set(pathOf(url), url);
        if (!samePage) this.scrollTo(this.scrolls.get(url) ?? 0);
      }
    });

    const loggedIn = inject(AuthStore).isLoggedIn;
    effect(() => {
      if (!loggedIn()) {
        untracked(() => this.last.set({}));
        this.scrolls.clear();
        this.addresses.clear();
      }
    });
  }

  /** Where the link of a section leads: back to the last page there, or to its start from inside it. The guide opens
   * at the topic of this page. */
  link(section: string): string {
    if (section === GUIDE && !this.isIn(GUIDE)) {
      return guideLink(this.url());
    }
    return this.isIn(section) ? section : (this.last()[section] ?? section);
  }

  /** Where a list leads back to: with the filter, the order and the page it had. */
  list(path: string): string {
    return this.addresses.get(path) ?? path;
  }

  isIn(section: string): boolean {
    return sectionOf(this.url()) === section;
  }

  private scrollTo(top: number): void {
    const turn = ++this.waiting;
    const until = Date.now() + SCROLL_WAIT_MS;
    // The user scrolls or clicks meanwhile: leave the page where they want it.
    const stop = () => { if (turn === this.waiting) this.waiting++; };
    for (const type of ['wheel', 'touchstart', 'pointerdown', 'keydown']) {
      window.addEventListener(type, stop, { once: true, passive: true });
    }

    const attempt = () => {
      if (turn !== this.waiting) return;
      window.scrollTo({ top });
      if (window.scrollY < top - 1 && Date.now() < until) setTimeout(attempt, 50);
    };
    setTimeout(attempt);
  }
}

function sectionOf(url: string): string {
  return '/' + (pathOf(url).split('/')[1] ?? '');
}

function pathOf(url: string): string {
  return url.split(/[?#]/)[0];
}

import { Injectable, computed, effect, inject, signal, untracked } from '@angular/core';
import { NavigationEnd, Router } from '@angular/router';
import { LabsApi } from './api/labs-api';
import { Lab } from './api/lab.model';
import { AuthStore } from './auth/auth-store';

const REFRESH_MS = 30_000;
const TICK_MS = 5000;

// The labs that run now, for the bar at the top of every page. Pages that load the labs themselves
// hand them over with show(), so the bar follows at once.
@Injectable({ providedIn: 'root' })
export class RunningLabs {
  private readonly labsApi = inject(LabsApi);
  private readonly authStore = inject(AuthStore);
  private readonly router = inject(Router);

  private readonly labs = signal<Lab[]>([]);
  private readonly now = signal(Date.now());
  private started = false;

  readonly current = computed(() => {
    const lab = this.labs().find((l) => Date.parse(l.expiresAt) > this.now());
    return lab ? { lab, minutes: Math.max(1, Math.round((Date.parse(lab.expiresAt) - this.now()) / 60_000)) } : null;
  });

  /** The room of this session where a lab runs, or null. */
  slugIn(sessionId: string): string | null {
    return this.labs().find((lab) => lab.sessionId === sessionId && Date.parse(lab.expiresAt) > this.now())?.roomSlug ?? null;
  }

  constructor() {
    effect(() => {
      if (!this.canLoad()) {
        untracked(() => this.labs.set([]));
      }
    });
  }

  /** Called once by the app. Everything else about labs comes from the pages. */
  start(): void {
    if (this.started) {
      return;
    }
    this.started = true;
    this.router.events.subscribe((event) => event instanceof NavigationEnd && this.refresh());
    setInterval(() => this.refresh(), REFRESH_MS);
    setInterval(() => this.now.set(Date.now()), TICK_MS);
  }

  show(labs: Lab[]): void {
    this.now.set(Date.now());
    this.labs.set(labs);
  }

  refresh(): void {
    if (this.canLoad()) {
      this.labsApi.getMine().subscribe({ next: (labs) => this.show(labs), error: () => undefined });
    }
  }

  // An account that still has the generated password may not load anything yet.
  private canLoad(): boolean {
    return this.authStore.isLoggedIn() && !this.authStore.mustChangePassword();
  }
}

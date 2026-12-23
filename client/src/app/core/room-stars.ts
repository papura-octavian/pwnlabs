import { Injectable, computed, effect, inject, signal } from '@angular/core';
import { EMPTY, Subject, catchError, concatMap } from 'rxjs';
import { RoomsApi } from './api/rooms-api';
import { AuthStore } from './auth/auth-store';

// The rooms a teacher gave a star. They belong to the account, so they are the same on every computer.
@Injectable({ providedIn: 'root' })
export class RoomStars {
  private readonly api = inject(RoomsApi);
  private readonly authStore = inject(AuthStore);
  private readonly teacherId = computed(() => (this.authStore.role() === 'Teacher' ? this.authStore.claims()!.sub : null));
  private readonly stars = signal<ReadonlySet<string>>(new Set());
  private readonly changes = new Subject<{ slug: string; starred: boolean }>();

  readonly slugs = this.stars.asReadonly();

  constructor() {
    // Another teacher can sign in without a reload.
    effect((onCleanup) => {
      const teacher = this.teacherId();
      this.stars.set(new Set());
      if (teacher) {
        const loading = this.api.getStarred().pipe(catchError(() => EMPTY)).subscribe((slugs) => this.stars.set(new Set(slugs)));
        onCleanup(() => loading.unsubscribe());
      }
    });

    // One after another, so the last click on a room is also the last one the server gets.
    this.changes.pipe(
      concatMap(({ slug, starred }) => this.api.setStar(slug, starred).pipe(
        catchError(() => {
          this.put(slug, !starred);
          return EMPTY;
        }),
      )),
    ).subscribe();
  }

  // The star changes at once, and back if the server did not save it.
  toggle(slug: string): void {
    const starred = !this.stars().has(slug);
    this.put(slug, starred);
    this.changes.next({ slug, starred });
  }

  private put(slug: string, starred: boolean): void {
    this.stars.update((stars) => {
      const next = new Set(stars);
      if (starred) {
        next.add(slug);
      } else {
        next.delete(slug);
      }
      return next;
    });
  }
}

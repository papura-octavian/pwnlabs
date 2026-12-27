import { Injectable, inject } from '@angular/core';
import { AuthStore } from './auth/auth-store';

/** The rooms as the teacher last saw them on the Rooms page, filtered and in order, for the way to the next one. */
@Injectable({ providedIn: 'root' })
export class RoomOrder {
  private readonly auth = inject(AuthStore);
  private last: { teacher?: string; slugs: string[] } = { slugs: [] };

  keep(slugs: string[]): void {
    this.last = { teacher: this.auth.claims()?.sub, slugs };
  }

  // Empty when this teacher did not come from a list that has the room.
  around(slug: string): string[] {
    const { teacher, slugs } = this.last;
    return teacher === this.auth.claims()?.sub && slugs.includes(slug) ? slugs : [];
  }
}

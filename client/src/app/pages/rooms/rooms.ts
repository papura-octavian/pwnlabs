import { Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';
import { RoomsApi } from '../../core/api/rooms-api';
import { UsersApi } from '../../core/api/users-api';
import { AuthStore } from '../../core/auth/auth-store';
import { RoomStars } from '../../core/room-stars';
import { findRooms, putWord, readLine, sameRooms, vocabulary } from '../../shared/room-filter/room-catalog';
import { RoomFilter } from '../../shared/room-filter/room-filter';
import { RoomTable } from '../../shared/room-table/room-table';

@Component({
  imports: [RoomFilter, RoomTable],
  selector: 'app-rooms',
  styleUrl: './rooms.scss',
  templateUrl: './rooms.html',
})
export class Rooms {
  private readonly roomsApi = inject(RoomsApi);
  private readonly usersApi = inject(UsersApi);
  private readonly authStore = inject(AuthStore);
  private readonly stars = inject(RoomStars);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  protected readonly rooms = toSignal(this.roomsApi.getAll());
  // Slugs of the rooms the current user has solved; empty when logged out.
  protected readonly solvedSlugs = signal<Set<string>>(new Set());

  // The filter stands in the address too, so it survives Back and can be sent to a colleague.
  protected readonly line = signal(this.lineInAddress());
  protected readonly found = computed(() => {
    const rooms = this.rooms() ?? [];
    return findRooms(rooms, readLine(this.line(), vocabulary(rooms, this.solvedSlugs(), this.stars.slugs())));
  }, { equal: sameRooms });

  constructor() {
    // The rooms list is public, but solves belong to a user, so ask only when logged in.
    if (this.authStore.isLoggedIn()) {
      this.usersApi.getMySolves().subscribe((slugs) => this.solvedSlugs.set(new Set(slugs)));
    }
  }

  protected setLine(line: string): void {
    this.line.set(line);
    this.router.navigate([], { relativeTo: this.route, queryParams: { q: line.trim() || null }, replaceUrl: true });
  }

  protected pick(word: string): void {
    this.setLine(putWord(this.line(), word));
  }

  // The space says that the last word is finished.
  private lineInAddress(): string {
    const line = this.route.snapshot.queryParamMap.get('q')?.trim();
    return line ? `${line} ` : '';
  }
}

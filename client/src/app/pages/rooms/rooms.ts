import { Component, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { RoomsApi } from '../../core/api/rooms-api';
import { UsersApi } from '../../core/api/users-api';
import { AuthStore } from '../../core/auth/auth-store';
import { RouterLink } from '@angular/router';
import { Icon } from '../../shared/icon/icon';

@Component({
  imports: [RouterLink, Icon],
  selector: 'app-rooms',
  styleUrl: './rooms.scss',
  templateUrl: './rooms.html',
})
export class Rooms {
  private readonly roomsApi = inject(RoomsApi);
  private readonly usersApi = inject(UsersApi);
  private readonly authStore = inject(AuthStore);

  protected readonly rooms = toSignal(this.roomsApi.getAll(), { initialValue: [] });
  // Slugs of the rooms the current user has solved; empty when logged out.
  protected readonly solvedSlugs = signal<Set<string>>(new Set());

  constructor() {
    // The rooms list is public, but solves belong to a user, so ask only when logged in.
    if (this.authStore.isLoggedIn()) {
      this.usersApi.getMySolves().subscribe((slugs) => this.solvedSlugs.set(new Set(slugs)));
    }
  }
}

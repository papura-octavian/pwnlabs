import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { Observable } from 'rxjs';
import { MyRoom } from '../../core/api/my-room.model';
import { MyRoomsApi } from '../../core/api/my-rooms-api';
import { Room } from '../../core/api/room.model';
import { RoomsApi } from '../../core/api/rooms-api';
import { StoreApi } from '../../core/api/store-api';
import { StoreRoom, storeImage } from '../../core/api/store.model';
import { UsersApi } from '../../core/api/users-api';
import { AuthStore } from '../../core/auth/auth-store';
import { RoomStars } from '../../core/room-stars';
import { downloadFile } from '../../shared/csv';
import { findRooms, putWord, readLine, sameRooms, vocabulary } from '../../shared/room-filter/room-catalog';
import { RoomFilter } from '../../shared/room-filter/room-filter';
import { RoomModel } from './room-model/room-model';
import { RoomNote, RoomTable } from '../../shared/room-table/room-table';

const REFRESH_MS = 2000;
// How many rooms are offered to a teacher who has none.
const FIRST_ROOMS = 10;

function noteOf(mine: MyRoom): RoomNote {
  const locked = !mine.usable;
  if (mine.status === 'Building') {
    return { text: !mine.storeSlug ? 'Building and testing' : locked ? 'Installing' : 'Updating', kind: 'busy', locked };
  }
  if (mine.status === 'Failed') {
    return {
      text: locked ? (mine.storeSlug ? 'Installing failed' : 'Failed') : `Last ${mine.storeSlug ? 'update' : 'upload'} failed, the old version is in use`,
      kind: 'failed', locked,
    };
  }
  return { text: mine.verification === 'NotTested' ? 'Made by you. Solve it once to use it' : 'Made by you' };
}

// The rooms of a teacher: installed from the store or made by them.
@Component({
  imports: [RoomFilter, RoomModel, RoomTable, RouterLink],
  selector: 'app-rooms',
  styleUrl: './rooms.scss',
  templateUrl: './rooms.html',
})
export class Rooms {
  private readonly roomsApi = inject(RoomsApi);
  private readonly myRoomsApi = inject(MyRoomsApi);
  private readonly storeApi = inject(StoreApi);
  private readonly stars = inject(RoomStars);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private timer?: ReturnType<typeof setTimeout>;
  // The room a chosen file replaces; undefined for a new room.
  private replacing?: string;

  // Rooms that can be used, and what is known about the ones made here or still on their way.
  private readonly ready = signal<Room[] | null>(null);
  private readonly mine = signal<MyRoom[] | null>(null);
  protected readonly rooms = computed(() => {
    const ready = this.ready();
    const mine = this.mine();
    return ready && mine && [...ready, ...mine.filter((room) => !room.usable).map((room) => ({ ...room.room, slug: room.slug }))];
  }, { equal: (a, b) => a === b || (!!a && !!b && sameRooms(a, b)) });
  protected readonly mineBySlug = computed(() => new Map((this.mine() ?? []).map((room) => [room.slug, room])));
  protected readonly notes = computed(() => new Map((this.mine() ?? []).map((room) => [room.slug, noteOf(room)])));
  // Offered while the list is empty.
  protected readonly first = signal<StoreRoom[]>([]);
  protected readonly storeImage = storeImage;
  protected readonly slugsOf = (rooms: StoreRoom[]) => rooms.map((room) => room.slug);

  // Slugs of the rooms the current user has solved.
  protected readonly solvedSlugs = signal<Set<string>>(new Set());

  // The filter stands in the address too, so it survives Back and can be sent to a colleague.
  protected readonly line = signal(this.lineInAddress());
  protected readonly found = computed(() => {
    const rooms = this.rooms() ?? [];
    return findRooms(rooms, readLine(this.line(), vocabulary(rooms, this.solvedSlugs(), this.stars.slugs())));
  }, { equal: sameRooms });

  // The room whose part is open, and what is asked or shown there.
  protected readonly open = signal<string | null>(null);
  // The last one that was open: its part stays while it closes, or it would be empty at once.
  protected readonly shown = signal<string | null>(null);
  protected readonly asked = signal(false);
  protected readonly logged = signal(false);
  protected readonly busy = signal(false);
  protected readonly error = signal('');

  constructor() {
    this.loadRooms();
    this.loadMine();
    if (inject(AuthStore).isLoggedIn()) {
      inject(UsersApi).getMySolves().subscribe((slugs) => this.solvedSlugs.set(new Set(slugs)));
    }
    inject(DestroyRef).onDestroy(() => clearTimeout(this.timer));
  }

  protected setLine(line: string): void {
    this.line.set(line);
    this.router.navigate([], { relativeTo: this.route, queryParams: { q: line.trim() || null }, replaceUrl: true });
  }

  protected pick(word: string): void {
    this.setLine(putWord(this.line(), word));
  }

  protected setOpen(slug: string | null): void {
    this.open.set(slug);
    this.shown.update((before) => slug ?? before);
    this.asked.set(false);
    // While a room is built, or after that failed, the log is what matters.
    this.logged.set(!!slug && (this.mineBySlug().get(slug)?.status ?? 'Ready') !== 'Ready');
  }

  protected chooseFile(input: HTMLInputElement, slug?: string): void {
    this.replacing = slug;
    input.click();
  }

  protected fileChosen(input: HTMLInputElement): void {
    const file = input.files?.[0];
    // Emptied, so that choosing the same file again counts as a change.
    input.value = '';
    if (file) {
      this.run(this.myRoomsApi.upload(file, this.replacing), (room) => this.show(room.slug));
    }
  }

  protected testAgain(slug: string): void {
    this.run(this.myRoomsApi.testAgain(slug), () => this.show(slug));
  }

  protected install(slugs: string[]): void {
    this.run(this.storeApi.install(slugs), (problem) => this.error.set(problem ?? ''));
  }

  // A room from the store only leaves the list; a room made here is deleted.
  protected remove(room: Room): void {
    this.run(room.storeSlug ? this.storeApi.remove(room.storeSlug) : this.myRoomsApi.delete(room.slug), () => this.setOpen(null));
  }

  protected downloadTemplate(): void {
    this.myRoomsApi.getTemplate().subscribe({
      next: (file) => downloadFile('pwnlabs-room-template.zip', file),
      error: () => this.error.set('The template could not be downloaded.'),
    });
  }

  private show(slug: string): void {
    // A filter could hide the new room.
    if (this.line()) {
      this.setLine('');
    }
    this.open.set(slug);
    this.asked.set(false);
    this.logged.set(true);
  }

  private run<T>(request: Observable<T>, done: (result: T) => void): void {
    this.busy.set(true);
    this.error.set('');
    request.subscribe({
      next: (result) => {
        this.busy.set(false);
        done(result);
        this.loadMine();
        this.loadRooms();
      },
      error: (response: HttpErrorResponse) => {
        this.busy.set(false);
        this.error.set(response.error?.detail ?? 'That did not work. Try again.');
      },
    });
  }

  private loadRooms(): void {
    this.roomsApi.getAll().subscribe({
      next: (rooms) => {
        this.ready.set(rooms);
        if (!rooms.length && !this.first().length) {
          this.storeApi.getAll().subscribe({
            next: (store) => this.first.set(store.rooms.filter((room) => room.difficulty === 'Intro').slice(0, FIRST_ROOMS)),
            error: () => this.first.set([]),
          });
        }
      },
      error: () => this.error.set('Your rooms could not be loaded. Reload the page.'),
    });
  }

  private loadMine(): void {
    clearTimeout(this.timer);
    this.myRoomsApi.getAll().subscribe({
      next: (mine) => {
        const building = (list: MyRoom[] | null) => new Set(list?.filter((room) => room.status === 'Building').map((room) => room.slug));
        const now = building(mine);
        const finished = [...building(this.mine())].some((slug) => !now.has(slug));
        this.mine.set(mine);
        if (finished) {
          this.loadRooms();
        }
        clearTimeout(this.timer);
        if (now.size) {
          this.timer = setTimeout(() => this.loadMine(), REFRESH_MS);
        }
      },
      error: () => this.error.set('Your rooms could not be loaded. Reload the page.'),
    });
  }

  // The space says that the last word is finished.
  private lineInAddress(): string {
    const line = this.route.snapshot.queryParamMap.get('q')?.trim();
    return line ? `${line} ` : '';
  }
}

import { Component, DestroyRef, computed, inject, linkedSignal, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { RouterLink } from '@angular/router';
import { Observable } from 'rxjs';
import { MyRoomsApi } from '../../core/api/my-rooms-api';
import { MyRoom, StoreRoom } from '../../core/api/my-room.model';
import { downloadFile } from '../../shared/csv';
import { RoomStars } from '../../core/room-stars';
import { categoryName, findRooms, readLine, vocabulary } from '../../shared/room-filter/room-catalog';
import { RoomFilter } from '../../shared/room-filter/room-filter';

const REFRESH_MS = 2000;
// How many rooms of the store stand on the page before "Show more".
const STORE_STEP = 40;

@Component({
  imports: [RouterLink, RoomFilter],
  selector: 'app-my-rooms',
  styleUrl: './my-rooms.scss',
  templateUrl: './my-rooms.html',
})
export class MyRooms {
  protected readonly categoryName = categoryName;
  private readonly api = inject(MyRoomsApi);
  private timer?: ReturnType<typeof setTimeout>;
  // The room a chosen file replaces; undefined for a new room.
  private replacing?: string;

  protected readonly rooms = signal<MyRoom[] | undefined>(undefined);
  protected readonly store = signal<StoreRoom[]>([]);
  // The rooms whose log is open, and the one that may be deleted.
  protected readonly open = signal<ReadonlySet<string>>(new Set());
  protected readonly asked = signal<string | null>(null);

  private readonly stars = inject(RoomStars);
  protected readonly line = signal('');
  private readonly found = computed(() => {
    const slugs = new Set(findRooms(this.store(), readLine(this.line(), vocabulary(this.store(), null, this.stars.slugs()))).map((r) => r.slug));
    return this.store().filter((room) => slugs.has(room.slug));
  });
  // Another line starts again from the top.
  protected readonly limit = linkedSignal({ source: this.line, computation: () => STORE_STEP });
  protected readonly shown = computed(() => this.found().slice(0, this.limit()));
  protected readonly more = computed(() => this.found().length - this.shown().length);
  protected readonly busy = signal(false);
  protected readonly error = signal('');

  constructor() {
    this.load();
    this.loadStore();
    inject(DestroyRef).onDestroy(() => clearTimeout(this.timer));
  }

  protected statusOf(room: MyRoom): string {
    if (room.status === 'Building') {
      return 'Building and testing';
    }
    if (room.status === 'Failed') {
      return room.usable ? 'Last upload failed, the old version is in use' : 'Failed';
    }
    return { Automatic: 'Verified automatically', Manual: 'Tested by you', NotTested: 'Solve it once to use it' }[room.verification];
  }

  // The same block as everywhere: full when the room is good, a ring while the server works on it.
  protected cellOf(room: MyRoom): string {
    if (room.status === 'Building') {
      return 'cell tried now';
    }
    return `cell ${room.status === 'Failed' ? 'copied' : room.verification === 'NotTested' ? 'tried' : 'solved'}`;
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
      this.addRoom(this.api.upload(file, this.replacing));
    }
  }

  protected install(room: StoreRoom): void {
    this.addRoom(this.api.install(room.slug));
  }

  protected testAgain(room: MyRoom): void {
    this.run(this.api.testAgain(room.slug), () => this.openLog(room.slug));
  }

  protected delete(room: MyRoom): void {
    this.run(this.api.delete(room.slug), () => {
      this.asked.set(null);
      this.loadStore();
    });
  }

  protected toggleLog(slug: string): void {
    this.open.update((open) => {
      const next = new Set(open);
      if (!next.delete(slug)) {
        next.add(slug);
      }
      return next;
    });
  }

  private openLog(slug: string): void {
    this.open.update((open) => new Set(open).add(slug));
  }

  protected downloadTemplate(): void {
    this.api.getTemplate().subscribe({
      next: (file) => downloadFile('pwnlabs-room-template.zip', file),
      error: () => this.error.set('The template could not be downloaded.'),
    });
  }

  private addRoom(request: Observable<MyRoom>): void {
    this.run(request, (room) => {
      this.openLog(room.slug);
      this.loadStore();
    });
  }

  private run<T>(request: Observable<T>, done: (result: T) => void): void {
    this.busy.set(true);
    this.error.set('');
    request.subscribe({
      next: (result) => {
        this.busy.set(false);
        done(result);
        this.load();
      },
      error: (response: HttpErrorResponse) => {
        this.busy.set(false);
        this.error.set(response.error?.detail ?? 'That did not work. Try again.');
      },
    });
  }

  private load(): void {
    clearTimeout(this.timer);
    this.api.getAll().subscribe({
      next: (rooms) => {
        this.rooms.set(rooms);
        if (rooms.some((room) => room.status === 'Building')) {
          this.timer = setTimeout(() => this.load(), REFRESH_MS);
        }
      },
      error: () => this.error.set('Your rooms could not be loaded. Reload the page.'),
    });
  }

  private loadStore(): void {
    this.api.getStore().subscribe({ next: (rooms) => this.store.set(rooms), error: () => this.store.set([]) });
  }
}

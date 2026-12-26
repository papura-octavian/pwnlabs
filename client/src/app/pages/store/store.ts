import { Component, DestroyRef, computed, inject, linkedSignal, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { Observable } from 'rxjs';
import { StoreApi } from '../../core/api/store-api';
import { StoreList, StoreRoom, storeImage } from '../../core/api/store.model';
import { count } from '../../shared/cells';
import { categoryName, findRooms, readLine, vocabulary } from '../../shared/room-filter/room-catalog';
import { RoomFilter } from '../../shared/room-filter/room-filter';
import { megabytes, memoryOf } from '../../shared/room-memory';

const REFRESH_MS = 3000;
const STEP = 48;
const memory = (room: StoreRoom) => memoryOf(room)?.usual ?? 0;

const ORDERS: { name: string; compare: (a: StoreRoom, b: StoreRoom) => number }[] = [
  { name: 'Easiest first', compare: () => 0 },
  { name: 'Least memory', compare: (a, b) => memory(a) - memory(b) },
  { name: 'Most points', compare: (a, b) => b.points - a.points },
];

function ago(iso: string): string {
  const minutes = Math.floor((Date.now() - new Date(iso).getTime()) / 60000);
  if (minutes < 1) {
    return 'just now';
  }
  return minutes < 60 ? `${count(minutes, 'minute')} ago` : `${count(Math.floor(minutes / 60), 'hour')} ago`;
}

@Component({
  imports: [DatePipe, RouterLink, RoomFilter],
  selector: 'app-store',
  styleUrl: './store.scss',
  templateUrl: './store.html',
})
export class Store {
  private readonly api = inject(StoreApi);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private timer?: ReturnType<typeof setTimeout>;

  protected readonly list = signal<StoreList | null>(null);
  protected readonly rooms = computed(() => this.list()?.rooms ?? []);
  protected readonly marks = computed(() => {
    const slugs = (has: (room: StoreRoom) => boolean) => new Set(this.rooms().filter(has).map((room) => room.slug));
    return { installed: slugs((room) => !!room.roomSlug), updates: slugs((room) => room.state === 'Update') };
  });
  protected readonly checked = computed(() => {
    const at = this.list()?.checkedAt;
    return at ? ago(at) : null;
  });

  // Installed when the page was opened: those are on the Rooms page. A room installed from here stays where it is.
  protected readonly installed = signal<ReadonlySet<string>>(new Set());
  protected readonly showInstalled = signal(this.route.snapshot.queryParamMap.has('installed'));
  protected readonly shown = computed(() =>
    this.showInstalled() ? this.rooms() : this.rooms().filter((room) => room.state !== 'Installed' || !this.installed().has(room.slug)),
  );

  protected readonly line = signal(this.lineInAddress());
  protected readonly orders = ORDERS;
  protected readonly order = signal(ORDERS[0]);
  // Every room that fits the words, also the hidden ones.
  private readonly fitting = computed(() => {
    const words = vocabulary(this.rooms(), null, new Set(), this.marks());
    return (findRooms(this.rooms(), readLine(this.line(), words)) as StoreRoom[]).sort(this.order().compare);
  });
  private readonly found = computed(() => {
    const shown = new Set(this.shown());
    return this.fitting().filter((room) => shown.has(room));
  });
  protected readonly onlyHiddenFit = computed(() => !this.found().length && this.fitting().length > 0);
  // Another line or order starts again from the top.
  private readonly limit = linkedSignal({ source: () => [this.line(), this.order(), this.showInstalled()], computation: () => STEP });
  protected readonly more = computed(() => Math.min(STEP, this.found().length - this.limit()));
  protected readonly cards = computed(() =>
    this.found().slice(0, this.limit()).map((room) => ({
      room,
      image: room.hasImage ? storeImage(room) : null,
      info: `${categoryName(room.category)}, ${room.difficulty.toLowerCase()}, ${count(room.points, 'point')}`,
      memory: `${megabytes(memory(room))} a student`,
      needs: [room.usesAi ? 'AI model' : '', room.needsKali ? 'Kali' : '', (room.players ?? 1) > 1 ? 'for two' : ''].filter(Boolean).join(', '),
    })),
  );

  protected readonly free = computed(() => this.found().filter((room) => room.state === 'Available').map((room) => room.slug));
  protected readonly working = computed(() => this.rooms().filter((room) => room.state === 'Installing').length);
  protected readonly busy = signal(false);
  protected readonly error = signal('');
  protected readonly count = count;

  constructor() {
    this.load(this.api.getAll());
    inject(DestroyRef).onDestroy(() => clearTimeout(this.timer));
  }

  protected setLine(line: string): void {
    this.line.set(line);
    this.writeAddress();
  }

  protected setShowInstalled(show: boolean): void {
    this.showInstalled.set(show);
    this.writeAddress();
  }

  protected showMore(): void {
    this.limit.update((limit) => limit + STEP);
  }

  protected check(): void {
    this.load(this.api.check());
  }

  protected install(slugs: string[]): void {
    this.busy.set(true);
    this.error.set('');
    this.api.install(slugs).subscribe({
      next: (problem) => {
        this.error.set(problem ?? '');
        this.load(this.api.getAll());
      },
      error: (response: HttpErrorResponse) => {
        this.error.set(response.error?.detail ?? 'The rooms could not be installed. Try again.');
        this.load(this.api.getAll());
      },
    });
  }

  private load(request: Observable<StoreList>): void {
    clearTimeout(this.timer);
    request.subscribe({
      next: (list) => {
        this.busy.set(false);
        if (!this.list()) {
          this.installed.set(new Set(list.rooms.filter((room) => room.state === 'Installed').map((room) => room.slug)));
        }
        this.list.set(list);
        // Asked again only while something changes by itself.
        clearTimeout(this.timer);
        if (this.working()) {
          this.timer = setTimeout(() => this.load(this.api.getAll()), REFRESH_MS);
        }
      },
      error: () => {
        this.busy.set(false);
        this.error.set('The store could not be loaded. Reload the page.');
      },
    });
  }

  private writeAddress(): void {
    const queryParams = { q: this.line().trim() || null, installed: this.showInstalled() ? 1 : null };
    this.router.navigate([], { relativeTo: this.route, queryParams, replaceUrl: true });
  }

  // The space says that the last word is finished.
  private lineInAddress(): string {
    const line = this.route.snapshot.queryParamMap.get('q')?.trim();
    return line ? `${line} ` : '';
  }
}

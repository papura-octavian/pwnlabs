import { Component, DestroyRef, ElementRef, computed, inject, linkedSignal, signal, viewChild } from '@angular/core';
import { DatePipe, formatDate } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { Observable } from 'rxjs';
import { StoreApi } from '../../core/api/store-api';
import { StoreList, StoreRoom, storeImage } from '../../core/api/store.model';
import { Level } from '../../shared/level/level';
import { count } from '../../shared/cells';
import { PageSize, Pager } from '../../shared/pager/pager';
import { pageOf, readPage, readSize, viewParams } from '../../shared/pager/pages';
import { categoryName, findRooms, readLine, vocabulary } from '../../shared/room-filter/room-catalog';
import { RoomFilter } from '../../shared/room-filter/room-filter';
import { megabytes, memoryOf } from '../../shared/room-memory';

const REFRESH_MS = 3000;
const NEW_DAYS = 30;
const memory = (room: StoreRoom) => memoryOf(room)?.usual ?? 0;

// The first one is the usual order; the others stand in the address with their word.
const ORDERS: { name: string; word: string | null; compare: (a: StoreRoom, b: StoreRoom) => number }[] = [
  { name: 'Easiest first', word: null, compare: () => 0 },
  { name: 'Newest first', word: 'newest', compare: (a, b) => (b.added ?? '').localeCompare(a.added ?? '') },
  { name: 'Least memory', word: 'memory', compare: (a, b) => memory(a) - memory(b) },
  { name: 'Most points', word: 'points', compare: (a, b) => b.points - a.points },
];

// Rooms that came in the last days, but not the ones the store opened with: on that day everything was new.
function newRooms(rooms: StoreRoom[]): ReadonlySet<string> {
  const day = (room: StoreRoom) => room.added!.slice(0, 10);
  const dated = rooms.filter((room) => room.added);
  const opened = dated.map(day).sort()[0];
  const since = new Date(Date.now() - NEW_DAYS * 86_400_000).toISOString();
  return new Set(dated.filter((room) => day(room) > opened && room.added! > since).map((room) => room.slug));
}

function ago(iso: string): string {
  const minutes = Math.floor((Date.now() - new Date(iso).getTime()) / 60000);
  if (minutes < 1) {
    return 'just now';
  }
  return minutes < 60 ? `${count(minutes, 'minute')} ago` : `${count(Math.floor(minutes / 60), 'hour')} ago`;
}

@Component({
  imports: [DatePipe, Level, PageSize, Pager, RouterLink, RoomFilter],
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
  protected readonly order = signal(ORDERS.find((order) => order.word === this.route.snapshot.queryParamMap.get('sort')) ?? ORDERS[0]);
  // Every room that fits the words, also the hidden ones.
  private readonly fitting = computed(() => {
    const words = vocabulary(this.rooms(), null, new Set(), this.marks());
    return (findRooms(this.rooms(), readLine(this.line(), words)) as StoreRoom[]).sort(this.order().compare);
  });
  protected readonly found = computed(() => {
    const shown = new Set(this.shown());
    return this.fitting().filter((room) => shown.has(room));
  });
  protected readonly onlyHiddenFit = computed(() => !this.found().length && this.fitting().length > 0);
  protected readonly size = signal(readSize(this.route.snapshot.queryParamMap));
  // Another line, order or size starts again from the first page.
  protected readonly page = linkedSignal<unknown, number>({
    source: () => [this.line(), this.order(), this.size(), this.showInstalled()],
    computation: (_, before) => (before ? 0 : readPage(this.route.snapshot.queryParamMap)),
  });
  private readonly bar = viewChild<ElementRef<HTMLElement>>('bar');
  private readonly fresh = computed(() => newRooms(this.rooms()));
  protected readonly cards = computed(() => {
    const { from, to } = pageOf(this.found().length, this.size(), this.page());
    const added = (room: StoreRoom) => (this.order().word === 'newest' && room.added ? `, added ${formatDate(room.added, 'd MMM', 'en-US')}` : '');
    return this.found().slice(from, to).map((room) => ({
      room,
      isNew: this.fresh().has(room.slug),
      image: room.hasImage ? storeImage(room) : null,
      info: `${categoryName(room.category)}, ${count(room.points, 'point')}${added(room)}`,
      memory: `${megabytes(memory(room))} a student`,
      needs: [room.usesAi ? 'AI model' : '', room.needsKali ? 'Kali' : '', room.needsRoot ? 'root in its lab' : '', (room.players ?? 1) > 1 ? 'for two' : ''].filter(Boolean).join(', '),
    }));
  });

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

  protected setOrder(order: (typeof ORDERS)[number]): void {
    this.order.set(order);
    this.writeAddress();
  }

  protected setSize(size: number): void {
    this.size.set(size);
    this.writeAddress();
  }

  protected turn(page: number): void {
    this.page.set(page);
    this.writeAddress();
    // The buttons are under the list, and a new page is read from its top.
    this.bar()?.nativeElement.scrollIntoView?.();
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
    const queryParams = { q: this.line().trim() || null, installed: this.showInstalled() ? 1 : null, sort: this.order().word, ...viewParams(this.size(), this.page()) };
    this.router.navigate([], { relativeTo: this.route, queryParams, replaceUrl: true });
  }

  // The space says that the last word is finished.
  private lineInAddress(): string {
    const line = this.route.snapshot.queryParamMap.get('q')?.trim();
    return line ? `${line} ` : '';
  }
}

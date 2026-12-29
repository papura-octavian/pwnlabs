import { NgTemplateOutlet } from '@angular/common';
import { Component, DestroyRef, ElementRef, computed, effect, inject, linkedSignal, signal, untracked, viewChild } from '@angular/core';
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
import { RoomOrder } from '../../core/room-order';
import { RoomStars } from '../../core/room-stars';
import { Level } from '../../shared/level/level';
import { count } from '../../shared/cells';
import { downloadFile } from '../../shared/csv';
import { PageSize, Pager } from '../../shared/pager/pager';
import { ALL, pageOf, readPage, readSize, viewParams } from '../../shared/pager/pages';
import { categoryName, findRooms, readLine, sameRooms, vocabulary } from '../../shared/room-filter/room-catalog';
import { RoomFilter } from '../../shared/room-filter/room-filter';
import { megabytes, memoryOf } from '../../shared/room-memory';
import { Star } from '../../shared/star/star';
import { RoomModel } from './room-model/room-model';

const REFRESH_MS = 2000;
// How many rooms are offered to a teacher who has none.
const FIRST_ROOMS = 10;
// Below this width the chosen room has no place next to the list.
const NARROW = '(max-width: 1080px)';

const memory = (room: Room) => memoryOf(room)?.usual ?? 0;

// The first one is the usual order; the others stand in the address with their word.
const ORDERS: { name: string; word: string | null; compare: (a: Room, b: Room, starred: ReadonlySet<string>) => number }[] = [
  { name: 'Easiest first', word: null, compare: () => 0 },
  { name: 'Newest first', word: 'newest', compare: (a, b) => (b.added ?? '').localeCompare(a.added ?? '') },
  { name: 'Least memory', word: 'memory', compare: (a, b) => memory(a) - memory(b) },
  { name: 'Starred first', word: 'starred', compare: (a, b, starred) => Number(starred.has(b.slug)) - Number(starred.has(a.slug)) },
];

// A few words next to the title of a room.
interface RoomNote {
  text: string;
  kind?: 'busy' | 'failed';
  // There is nothing to open yet.
  locked?: boolean;
}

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

const imageOf = (room: Room) => (room.storeSlug ? storeImage({ slug: room.storeSlug, version: room.version ?? 1 }) : null);
const infoOf = (room: Room) =>
  [categoryName(room.category), room.topic, count(room.points, 'point')].filter(Boolean).join(', ');
const needsOf = (room: Room) =>
  [room.needsKali ? 'Kali' : 'Browser', room.usesAi ? 'AI model' : '', room.needsRoot ? 'root in its lab' : '', (room.players ?? 1) > 1 ? 'for two' : ''].filter(Boolean).join(', ');

// The rooms of a teacher: installed from the store or made by them.
@Component({
  imports: [Level, NgTemplateOutlet, PageSize, Pager, RoomFilter, RoomModel, RouterLink, Star],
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
  private readonly params = this.route.snapshot.queryParamMap;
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

  protected readonly orders = ORDERS;
  protected readonly order = signal(ORDERS.find((order) => order.word === this.params.get('sort')) ?? ORDERS[0]);
  // The filter stands in the address too, so it survives Back and can be sent to a colleague.
  protected readonly line = signal(this.lineInAddress());
  protected readonly found = computed(() => {
    const rooms = this.rooms() ?? [];
    const starred = this.stars.slugs();
    return findRooms(rooms, readLine(this.line(), vocabulary(rooms, this.solvedSlugs(), starred)))
      .sort((a, b) => this.order().compare(a, b, starred));
  }, { equal: sameRooms });
  protected readonly size = signal(readSize(this.params));
  // Another line, order or size starts again from the first page.
  protected readonly page = linkedSignal<unknown, number>({
    source: () => [this.line(), this.order(), this.size()],
    computation: (_, before) => (before ? 0 : readPage(this.params)),
  });
  private readonly bar = viewChild<ElementRef<HTMLElement>>('bar');
  protected readonly rows = computed(() => {
    const { from, to } = pageOf(this.found().length, this.size(), this.page());
    return this.found().slice(from, to).map((room) => ({
      room, image: imageOf(room), info: infoOf(room), needs: needsOf(room), note: this.notes().get(room.slug),
    }));
  });

  // The room somebody pressed. Next to the list there is always one: the first, until another is pressed.
  private readonly pressed = signal(this.params.get('room'));
  protected readonly narrow = signal(false);
  protected readonly chosen = computed(() => {
    const rooms = this.rows().map((row) => row.room);
    return rooms.find((room) => room.slug === this.pressed()) ?? (this.narrow() ? undefined : rooms[0]);
  });
  protected readonly chosenList = computed(() => (this.chosen() ? [this.chosen()!] : []));
  private readonly chosenSlug = computed(() => this.chosen()?.slug);
  // Asked about removing it, and its log. While a room is built, or after that failed, the log is what matters.
  protected readonly asked = linkedSignal({ source: this.chosenSlug, computation: () => false });
  protected readonly logged = linkedSignal({
    source: this.chosenSlug,
    computation: (slug) => !!slug && untracked(() => this.mineBySlug().get(slug)?.status ?? 'Ready') !== 'Ready',
  });
  // A room that was just uploaded: its page is opened once the list has it.
  private readonly coming = signal<string | null>(null);
  // Pictures the store does not have now.
  protected readonly broken = signal<ReadonlySet<string>>(new Set());
  protected readonly imageOf = imageOf;
  protected readonly infoOf = infoOf;
  protected readonly busy = signal(false);
  protected readonly error = signal('');

  constructor() {
    this.loadRooms();
    this.loadMine();
    if (inject(AuthStore).isLoggedIn()) {
      inject(UsersApi).getMySolves().subscribe((slugs) => this.solvedSlugs.set(new Set(slugs)));
    }
    const width = window.matchMedia?.(NARROW);
    const fit = () => this.narrow.set(!!width?.matches);
    fit();
    width?.addEventListener?.('change', fit);
    inject(DestroyRef).onDestroy(() => {
      clearTimeout(this.timer);
      width?.removeEventListener?.('change', fit);
    });

    const order = inject(RoomOrder);
    effect(() => order.keep(this.found().filter((room) => !this.notes().get(room.slug)?.locked).map((room) => room.slug)));
    effect(() => {
      const place = this.found().findIndex((room) => room.slug === this.coming());
      if (place >= 0) {
        this.page.set(this.size() === ALL ? 0 : Math.floor(place / this.size()));
        this.coming.set(null);
        untracked(() => this.writeAddress());
      }
    });
  }

  protected setLine(line: string): void {
    this.line.set(line);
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
    this.pressed.set(null);
    this.writeAddress();
    // The buttons are under the list, and a new page is read from its top.
    this.bar()?.nativeElement.scrollIntoView?.();
  }

  // Under its row, a second press closes the room again.
  protected choose(slug: string): void {
    this.pressed.update((before) => (this.narrow() && before === slug ? null : slug));
    this.writeAddress();
  }

  protected hide(image: string): void {
    this.broken.update((images) => new Set(images).add(image));
  }

  protected paragraphsOf(room: Room): string[] {
    return room.description.split(/\n\s*\n/).map((text) => text.trim()).filter(Boolean);
  }

  protected factsOf(room: Room): { name: string; value: string }[] {
    const measured = room.resources?.memoryMb != null;
    return [
      ...(room.resources ? [{ name: 'Memory', value: `${measured ? '' : 'up to '}${megabytes(memory(room))} a student` }] : []),
      { name: 'Students work in', value: needsOf(room) },
      { name: 'Flags', value: String(room.flags?.length ?? 0) },
    ];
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
    this.run(room.storeSlug ? this.storeApi.remove(room.storeSlug) : this.myRoomsApi.delete(room.slug), () => this.pressed.set(null));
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
    this.pressed.set(slug);
    this.coming.set(slug);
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

  private writeAddress(): void {
    const queryParams = { q: this.line().trim() || null, sort: this.order().word, ...viewParams(this.size(), this.page()), room: this.pressed() };
    this.router.navigate([], { relativeTo: this.route, queryParams, replaceUrl: true });
  }

  // The space says that the last word is finished.
  private lineInAddress(): string {
    const line = this.params.get('q')?.trim();
    return line ? `${line} ` : '';
  }
}

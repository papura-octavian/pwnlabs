import { Component, computed, inject, linkedSignal, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { HttpErrorResponse } from '@angular/common/http';
import { toSignal } from '@angular/core/rxjs-interop';
import { catchError, of, throwError } from 'rxjs';
import { SessionsApi } from '../../core/api/sessions-api';
import { StudentRoom } from '../../core/api/session.model';
import { LiveSessions } from '../../core/live/live-sessions';
import { MessageAlert } from '../../core/live/message-alert';
import { RunningLabs } from '../../core/running-labs';
import { AuthStore } from '../../core/auth/auth-store';
import { count, flagCells } from '../../shared/cells';
import { Icon } from '../../shared/icon/icon';
import { Countdown } from '../../shared/countdown/countdown';
import { MessageList } from '../../shared/message-list/message-list';
import { RoomStrip } from '../../shared/room-strip/room-strip';
import { categoryName, levelName } from '../../shared/room-filter/room-catalog';
import { isSolved, isStarted, nextRoom, pointsOf, progressText } from '../../shared/session-rooms';

type Filter = 'todo' | 'solved' | 'all';

const FILTERS: { id: Filter; name: string; has: (room: StudentRoom) => boolean }[] = [
  { id: 'todo', name: 'To do', has: (room) => !isSolved(room) },
  { id: 'solved', name: 'Solved', has: isSolved },
  { id: 'all', name: 'All', has: () => true },
];

@Component({
  imports: [RouterLink, Countdown, Icon, MessageList, RoomStrip],
  selector: 'app-my-session',
  styleUrl: './my-session.scss',
  templateUrl: './my-session.html',
})
export class MySession {
  protected readonly alert = inject(MessageAlert);
  private readonly sessionsApi = inject(SessionsApi);
  private readonly runningLabs = inject(RunningLabs);
  private readonly id = inject(ActivatedRoute).snapshot.paramMap.get('id')!;
  protected readonly myId = inject(AuthStore).claims()?.sub;
  // Undefined while loading, null when there is no such session.
  protected readonly session = toSignal(inject(LiveSessions).watch(() => this.load(), this.id));

  protected readonly progressText = progressText;
  protected readonly count = count;
  private readonly rooms = computed(() => this.session()?.rooms ?? []);
  private readonly closed = computed(() => this.session()?.status === 'Closed');
  protected readonly running = computed(() => this.runningLabs.slugIn(this.id));
  protected readonly next = computed(() => nextRoom(this.rooms(), this.running()));
  protected readonly points = computed(() => pointsOf(this.rooms()));

  // The name of the room under the pointer.
  protected readonly pointed = signal<string | null>(null);
  protected readonly filter = linkedSignal<Filter>(() => (this.closed() ? 'all' : 'todo'));
  protected readonly tabs = computed(() => FILTERS.map(({ id, name, has }) => ({ id, name, count: this.rooms().filter(has).length })));

  protected readonly shown = computed(() => {
    const { has } = FILTERS.find((f) => f.id === this.filter())!;
    const items = this.rooms().map((room, i) => ({
      room,
      number: i + 1,
      running: room.slug === this.running(),
      solved: isSolved(room),
      flags: flagCells(room.foundFlags, room.totalFlags),
      note: this.note(room),
    })).filter((item) => has(item.room));
    if (this.filter() === 'todo') {
      // What was started comes first, the running lab before all.
      const place = (item: (typeof items)[number]) => (item.running ? 0 : item.room.foundFlags ? 1 : isStarted(item.room) ? 2 : 3);
      items.sort((a, b) => place(a) - place(b) || a.number - b.number);
    }
    return items;
  });

  private note(room: StudentRoom): string {
    const state = room.slug === this.running() ? 'Your lab is running. '
      : isSolved(room) ? 'Solved. '
      : room.foundFlags ? 'Some flags. '
      : room.tried ? 'Tried. ' : '';
    return `${state}${categoryName(room.category)}, ${levelName(room.difficulty).toLowerCase()}${room.needsKali ? ', best in Kali' : ''}`;
  }

  private load() {
    this.runningLabs.refresh();
    return this.sessionsApi.getMySession(this.id).pipe(
      catchError((err: HttpErrorResponse) => (err.status === 404 ? of(null) : throwError(() => err))),
    );
  }
}

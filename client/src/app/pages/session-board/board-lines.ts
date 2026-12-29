import { Component, computed, effect, input, linkedSignal, output, signal, untracked } from '@angular/core';
import { RouterLink } from '@angular/router';
import { SessionBoard } from '../../core/api/session.model';
import { count } from '../../shared/cells';
import { Icon } from '../../shared/icon/icon';
import { levelName } from '../../shared/room-filter/room-catalog';
import { Block, Selection, Status, Student, blocksOf, clock, foundIn, roomStats, shortTime, spent, ticks, wrongIn } from './board';

type Sort = 'points' | 'name' | 'help';

// With this many rooms or fewer there is place for their names above the lines.
const NAMED_ROOMS = 12;
// The blocks on the line of time grow this often, not every second.
const STEP_MS = 10_000;
const HIT_MS = 1000;

// Every student as a line, with a block for each room. A block fills with the flags of its room.
@Component({
  imports: [Icon, RouterLink],
  selector: 'app-board-lines',
  styleUrl: './board-lines.scss',
  templateUrl: './board-lines.html',
})
export class BoardLines {
  readonly board = input.required<SessionBoard>();
  readonly students = input.required<Student[]>();
  readonly statuses = input.required<Map<string, Status>>();
  readonly now = input.required<number>();
  readonly selected = input<Selection | null>(null);
  readonly picked = output<Selection | null>();

  protected readonly rowHeight = 46;
  protected readonly clock = clock;
  protected readonly sorts: { id: Sort; name: string }[] = [
    { id: 'points', name: 'points' }, { id: 'name', name: 'name' }, { id: 'help', name: 'who needs help' },
  ];

  protected readonly byTime = signal(false);
  protected readonly sort = signal<Sort>('points');
  // What is under the pointer.
  protected readonly pointed = signal<{ room: number; text: string } | null>(null);
  protected readonly inside = signal(false);
  // Blocks that have just got a flag.
  protected readonly fresh = signal<ReadonlySet<string>>(new Set());

  protected readonly closed = computed(() => this.board().session.status === 'Closed');
  protected readonly named = computed(() => this.board().rooms.length <= NAMED_ROOMS);
  private readonly start = computed(() => Date.parse(this.board().session.openedAt ?? ''));
  private readonly step = computed(() => (this.closed() ? this.now() : Math.ceil(this.now() / STEP_MS) * STEP_MS));

  protected readonly pickedId = computed(() => {
    const selected = this.selected();
    return selected?.kind === 'student' ? selected.id : null;
  });
  protected readonly litRoom = computed(() => {
    if (this.byTime()) {
      return null;
    }
    const selected = this.selected();
    return this.pointed()?.room ?? (selected?.kind === 'room' ? selected.room : null);
  });
  protected readonly readout = computed(() => this.pointed()?.text ?? (this.byTime()
    ? 'Press a student for their log. A block is as wide as the time spent.'
    : 'Press a student for their log, or a bar for the whole room.'));

  // The lines keep their order while the pointer is over them, so nobody presses the wrong student.
  private readonly order = linkedSignal<{ ids: string[]; hold: boolean }, string[]>({
    source: () => ({ ids: this.sorted(), hold: this.inside() }),
    computation: ({ ids, hold }, before) => (hold && before && before.value.length === ids.length ? before.value : ids),
  });
  protected readonly place = computed(() => {
    const places = new Map(this.order().map((id, i) => [id, i]));
    // Never without a place, also when the group has just changed.
    this.students().forEach((student, i) => places.has(student.id) || places.set(student.id, i));
    return places;
  });

  protected readonly bars = computed(() => {
    const students = this.students().length;
    const height = this.named() ? 26 : 70;
    const px = (n: number) => (students ? Math.round((height * n) / students) : 0);
    return roomStats(this.board().rooms, this.students()).map(({ room, index, tried, solved }) => ({
      index,
      title: room.title,
      label: `${room.title}, ${levelName(room.difficulty).toLowerCase()}: solved by ${solved} of ${students}, tried by ${tried}`,
      solved: px(solved),
      tried: px(tried - solved),
    }));
  });
  protected readonly ticks = computed(() => ticks(this.start(), this.step()));
  protected readonly blocks = computed(() => {
    const time = this.byTime() ? { start: this.start(), now: this.step() } : null;
    return new Map<string, Block[]>(this.students().map((student) => [student.id, blocksOf(student, this.board().rooms.length, time)]));
  });

  constructor() {
    let before: Map<string, number> | null = null;
    effect((onCleanup) => {
      const found = new Map(this.students().flatMap((s) => [...s.works.values()].map((work) => [s.id + work.room, foundIn(work)] as const)));
      const last = before;
      before = found;
      const fresh = [...found].filter(([key, n]) => last && n > (last.get(key) ?? 0)).map(([key]) => key);
      if (fresh.length) {
        untracked(() => this.fresh.set(new Set(fresh)));
        const timer = setTimeout(() => this.fresh.set(new Set()), HIT_MS);
        onCleanup(() => clearTimeout(timer));
      }
    });
  }

  protected show(byTime: boolean): void {
    this.byTime.set(byTime);
    this.pointed.set(null);
  }

  protected pick(id: string): void {
    this.picked.emit(this.pickedId() === id ? null : { kind: 'student', id });
  }

  protected pickBlock(student: Student, event: Event): void {
    const room = roomOf(event);
    if (room !== null) {
      this.picked.emit({ kind: 'student', id: student.id, room: student.works.has(room) ? room : undefined });
    }
  }

  protected point(student: Student, event: Event): void {
    const room = roomOf(event);
    if (room === null) {
      return;
    }
    const work = student.works.get(room);
    const wrong = work ? wrongIn(work) : 0;
    const what = work
      ? `${foundIn(work)} of ${count(work.flags.length, 'flag')}, ${shortTime(spent(work.visits, this.now()))}${wrong ? `, ${count(wrong, 'wrong flag')}` : ''}`
      : 'not tried';
    this.pointed.set({ room, text: `${student.name}, ${this.board().rooms[room].title}: ${what}` });
  }

  private sorted(): string[] {
    const students = [...this.students()];
    const statuses = this.statuses();
    // The server sends them by points, and who was faster first.
    if (this.sort() === 'name') {
      students.sort((a, b) => a.name.localeCompare(b.name));
    } else if (this.sort() === 'help') {
      students.sort((a, b) => statuses.get(b.id)!.help - statuses.get(a.id)!.help);
    }
    return students.map((student) => student.id);
  }
}

function roomOf(event: Event): number | null {
  const room = (event.target as HTMLElement).dataset['room'];
  return room === undefined ? null : Number(room);
}

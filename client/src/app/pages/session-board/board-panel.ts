import { Component, ElementRef, afterNextRender, computed, effect, input, linkedSignal, output, signal, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { LogEntry, SessionBoard } from '../../core/api/session.model';
import { count, flagCells } from '../../shared/cells';
import { levelName } from '../../shared/room-filter/room-catalog';
import { Icon } from '../../shared/icon/icon';
import { addLabel } from '../../shared/lab-panel/time-left';
import {
  Selection, Student, Visit, Work, clock, copiedFrom, foundIn, isDone, logText, logTone, shortTime, dayAndClock, spent, stopsIn, wrongIn,
} from './board';
import { FOLD_MS, TimeChange } from './time-change';

type Filter = 'all' | 'left' | 'log';

const MINUTE = 60_000;
// A longer pause between two labs is written in the list.
const BREAK_MS = 15 * MINUTE;
const BAR_PX = 100;

interface Row {
  key: string;
  name: string;
  time: string;
  flags: string[];
  live: boolean;
  width: number;
  marks: { left: number; css: string }[];
  text: string;
  events: { at: number; text: string; css: string }[];
  breakAfter: string | null;
}

// The right side of the board, for the student or the room that was pressed.
@Component({
  imports: [Icon, RouterLink, TimeChange],
  selector: 'app-board-panel',
  styleUrl: './board-panel.scss',
  templateUrl: './board-panel.html',
})
export class BoardPanel {
  readonly board = input.required<SessionBoard>();
  readonly students = input.required<Student[]>();
  readonly selection = input.required<Selection>();
  readonly now = input.required<number>();
  readonly log = input<LogEntry[]>([]);
  readonly busy = input(false);
  readonly closed = output<void>();
  readonly saveLog = output<void>();
  readonly timeChanged = output<number>();
  // The id of the lab that gets more time.
  readonly labExtended = output<string>();

  protected readonly clock = clock;
  protected readonly logText = logText;
  protected readonly logTone = logTone;
  private readonly list = viewChild<ElementRef<HTMLElement>>('list');

  protected readonly filter = signal<Filter>('all');
  readonly changingTime = signal(false);
  // The form stays until its place has closed.
  protected readonly timeForm = signal(false);
  protected readonly running = computed(() => ['Open', 'Paused'].includes(this.board().session.status));
  protected readonly student = computed(() => {
    const selection = this.selection();
    return selection.kind === 'student' ? this.students().find((s) => s.id === selection.id) : undefined;
  });
  private readonly roomIndex = computed(() => {
    const selection = this.selection();
    return selection.kind === 'room' ? selection.room : null;
  });

  // The row that is open. A block pressed on the board opens the last lab of that room.
  protected readonly open = linkedSignal<Selection, string | null>({
    source: this.selection,
    computation: (selection) => {
      if (selection.kind === 'room' || selection.room === undefined) {
        return null;
      }
      const visits = this.student()?.works.get(selection.room)?.visits.length ?? 0;
      return visits ? `${selection.room}-${visits - 1}` : null;
    },
  });

  protected readonly title = computed(() => this.student()?.name ?? this.board().rooms[this.roomIndex() ?? 0].title);
  protected readonly endsAt = computed(() =>
    Date.parse(this.board().session.endsAt ?? '') + (this.student()?.state?.extraMinutes ?? 0) * MINUTE);

  private readonly works = computed(() => [...(this.student()?.works.values() ?? [])]);
  // The students who tried the room that is open.
  private readonly inRoom = computed(() => {
    const room = this.roomIndex();
    return room === null ? [] : this.students().flatMap((student) => {
      const work = student.works.get(room);
      return work ? [{ student, work }] : [];
    });
  });

  // The labs of the student that run now, with what one press gives them.
  protected readonly labs = computed(() => (this.running() ? (this.student()?.state?.labs ?? []) : []).map((lab) => ({
    id: lab.id,
    text: `${this.board().rooms[lab.room]?.title ?? 'The lab'} stops at ${dayAndClock(Date.parse(lab.stopsAt), this.now())}`
      + (lab.stopsEarly ? ', because it is solved.' : lab.canGetMinutes ? '.' : ', with the session.'),
    add: this.board().labExtendMinutes && lab.canGetMinutes ? addLabel(lab.canGetMinutes) : null,
    atEnd: !lab.canGetMinutes,
  })));

  protected readonly about = computed(() => {
    const student = this.student();
    const rooms = this.board().rooms;
    if (!student) {
      const index = this.roomIndex()!;
      const { difficulty, points } = rooms[index];
      const solved = this.inRoom().filter(({ work }) => isDone(work)).length;
      return `Room ${index + 1}, ${levelName(difficulty).toLowerCase()}, ${count(points, 'point')}. Solved by ${solved} of ${this.students().length}.`;
    }
    const works = this.works();
    const time = works.reduce((sum, work) => sum + spent(work.visits, this.now()), 0);
    const wrong = works.reduce((sum, work) => sum + wrongIn(work), 0);
    const extra = student.state?.extraMinutes ?? 0;
    const inLabs = shortTime(time);
    return `${works.filter(isDone).length} of ${count(rooms.length, 'room')}, ${count(student.points, 'point')}. ` +
      `${time ? `${inLabs[0].toUpperCase()}${inLabs.slice(1)} in labs, ` : ''}${count(wrong, 'wrong flag')}.` +
      (extra ? ` Time changed by ${extra > 0 ? '+' : '-'}${shortTime(Math.abs(extra) * MINUTE)}.` : '');
  });

  protected readonly flags = computed(() => {
    const room = this.roomIndex();
    return room === null ? [] : this.board().rooms[room].flags.map((title, i) => ({
      title, found: this.inRoom().filter(({ work }) => work.flags[i] !== null).length,
    }));
  });

  protected readonly tabs = computed<{ id: Filter; name: string }[]>(() => {
    const works = this.student() ? this.works() : this.inRoom().map(({ work }) => work);
    const left = works.filter((work) => !isDone(work)).length;
    return [
      { id: 'all', name: `${this.student() ? 'Rooms tried' : 'Tried'} ${works.length}` },
      { id: 'left', name: `Not finished ${left}` },
      ...(this.student() ? [{ id: 'log' as const, name: 'Full log' }] : []),
    ];
  });

  protected readonly rows = computed<Row[]>(() => (this.student() ? this.labsOf(this.student()!) : this.studentsHere()));

  protected readonly rest = computed(() => {
    if (this.student()) {
      return this.works().length ? (this.rows().length ? '' : 'Nothing was left unfinished.') : 'No lab started yet.';
    }
    const tried = new Set(this.inRoom().map(({ student }) => student.id));
    const others = this.students().filter((student) => !tried.has(student.id)).map((student) => student.name);
    return others.length ? `Not tried by ${others.join(', ')}.` : '';
  });

  constructor() {
    effect((onCleanup) => {
      if (this.changingTime()) {
        this.timeForm.set(true);
      } else {
        const closed = setTimeout(() => this.timeForm.set(false), FOLD_MS);
        onCleanup(() => clearTimeout(closed));
      }
    });
    // Brings the room that was pressed on the board into view.
    afterNextRender(() => {
      const list = this.list()?.nativeElement;
      const row = this.open() && list?.querySelector<HTMLElement>(`[data-key="${this.open()}"]`);
      if (list && row) {
        list.scrollTop = row.offsetTop;
      }
    });
  }

  protected clockOf(at: string): string {
    return clock(Date.parse(at), true);
  }

  // The labs of a student, the last one first.
  private labsOf(student: Student): Row[] {
    const labs = this.works().filter((work) => this.filter() !== 'left' || !isDone(work))
      .flatMap((work) => work.visits.map((visit, i) => ({ work, visit, key: `${work.room}-${i}` })))
      .sort((a, b) => b.visit.start - a.visit.start);
    const longest = Math.max(1, ...labs.map(({ visit }) => spent([visit], this.now())));
    return labs.map(({ work, visit, key }, i) => {
      const before = labs[i + 1]?.visit.end;
      const pause = before ? visit.start - before : 0;
      return {
        ...this.row(student, work, [visit], this.board().rooms[work.room].title, key, longest),
        breakAfter: this.filter() === 'all' && pause > BREAK_MS ? shortTime(pause) : null,
      };
    });
  }

  // The students in one room: who solved it first, by how fast.
  private studentsHere(): Row[] {
    const time = (work: Work) => spent(work.visits, this.now());
    const here = this.inRoom().filter(({ work }) => this.filter() === 'all' || !isDone(work))
      .sort((a, b) => Number(isDone(b.work)) - Number(isDone(a.work)) || time(a.work) - time(b.work));
    const longest = Math.max(1, ...here.map(({ work }) => time(work)));
    return here.map(({ student, work }) => this.row(student, work, work.visits, student.name, student.id, longest));
  }

  private row(student: Student, work: Work, visits: Visit[], name: string, key: string, longest: number): Row {
    const room = this.board().rooms[work.room];
    const now = this.now();
    const time = spent(visits, now);
    const live = visits.some((visit) => visit.end === null);
    const until = visits.at(-1)?.end ?? now;
    // Where a moment falls on the bar, when the labs of a room stand one after another.
    const left = (at: number) => {
      const before = visits.reduce((sum, v) => sum + Math.max(0, Math.min(v.end ?? now, at) - v.start), 0);
      return Math.min(100, (100 * before) / Math.max(time, 1));
    };
    const events: (Row['events'][number] & { mark?: string })[] = visits.flatMap((visit) => [
      { at: visit.start, text: 'Started the lab', css: '' },
      ...visit.wrong.map((at) => ({ at, text: 'Wrong flag', css: 'muted', mark: 'wrong' })),
      ...visit.copied.map(({ at, from }) => ({ at, text: `Sent a flag that belongs to ${from}`, css: 'error', mark: 'copied' })),
      ...visit.found.map(({ flag, at }) => ({ at, text: `Found ${room.flags[flag]}`, css: 'success', mark: 'found' })),
      ...(visit.end === null ? [] : [{ at: visit.end, text: 'Lab stopped', css: '' }]),
    ]).sort((a, b) => a.at - b.at);
    const wrong = visits.reduce((sum, visit) => sum + visit.wrong.length, 0);
    const found = visits.length ? work.flags.filter((at) => at !== null && at <= until).length : foundIn(work);
    const state = !live ? '' : isDone(work) ? `, lab stops in ${stopsIn(student, now)}` : ' so far';
    return {
      key, name, live, events,
      time: visits.length ? clock(visits[0].start) : '',
      flags: flagCells(found, work.flags.length),
      width: Math.max(8, Math.round((BAR_PX * time) / longest)),
      marks: events.flatMap(({ at, mark }) => (mark ? [{ left: left(at), css: mark }] : [])),
      text: `${shortTime(time)}${state}${wrong ? `, ${count(wrong, 'wrong flag')}` : ''}${copiedFrom({ ...work, visits }) ? ', copied flag' : ''}`,
      breakAfter: null,
    };
  }
}

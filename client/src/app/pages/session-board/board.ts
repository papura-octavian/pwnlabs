import { BoardRoom, LogEntry, RunningLab, SessionBoard, StudentState } from '../../core/api/session.model';
import { count } from '../../shared/cells';
import { formatClock } from '../../shared/lab-panel/time-left';

// What the board shows, worked out from what the server sends. All times are milliseconds.

const MINUTE = 60_000;
// How long a room of each level usually takes, in minutes.
const USUAL_MINUTES: Record<string, number> = { Intro: 5, Easy: 8, Medium: 14, Hard: 24, RedTeam: 40 };
// Stuck: twice that long in a room, with more wrong flags than this.
const STUCK_WRONG_FLAGS = 2;
// Nobody has to start in the first moments of a session.
const START_MINUTES = 5;
const TICK_STEPS = [1, 2, 5, 10, 15, 30, 60, 120, 240, 480, 720, 1440];

// One lab, from its start to its stop. The end is null while it runs.
export interface Visit {
  start: number;
  end: number | null;
  wrong: number[];
  copied: { at: number; from: string }[];
  found: { flag: number; at: number }[];
}

// Everything a student did in one room. `room` is its position in the session.
export interface Work {
  room: number;
  visits: Visit[];
  // When each flag was found, or null.
  flags: (number | null)[];
}

export interface Student {
  id: string;
  name: string;
  points: number;
  state: StudentState | undefined;
  works: Map<number, Work>;
  // The lab that runs now.
  running: { work: Work; visit: Visit } | null;
}

export interface Status {
  note: string;
  tone: 'muted' | 'danger' | 'success';
  // Who needs help comes first in that order.
  help: number;
  stuck: boolean;
}

// What is open on the right: a student, maybe at one room, or a room.
export type Selection = { kind: 'student'; id: string; room?: number } | { kind: 'room'; room: number };

export interface Alert {
  who: string;
  what: string;
  danger: boolean;
  open: Selection;
}

export function readStudents(board: SessionBoard): Student[] {
  const states = new Map(board.students.map((state) => [state.studentId, state]));
  return board.rows.map((row) => {
    const state = states.get(row.studentId);
    const works = new Map<number, Work>();
    const workIn = (room: number) => {
      let work = works.get(room);
      if (!work) {
        work = { room, visits: [], flags: board.rooms[room].flags.map(() => null) };
        works.set(room, work);
      }
      return work;
    };

    let running: Student['running'] = null;
    for (const visit of state?.visits ?? []) {
      const work = workIn(visit.room);
      const own: Visit = {
        start: Date.parse(visit.startedAt),
        end: visit.endedAt ? Date.parse(visit.endedAt) : null,
        wrong: visit.wrongAt.map((at) => Date.parse(at)),
        copied: visit.copied.map(({ at, from }) => ({ at: Date.parse(at), from })),
        found: [],
      };
      work.visits.push(own);
      if (own.end === null) {
        running = { work, visit: own };
      }
    }
    for (const { room, flag, at } of state?.found ?? []) {
      const work = workIn(room);
      const time = Date.parse(at);
      work.flags[flag] = time;
      (work.visits.filter((visit) => visit.start <= time).at(-1) ?? work.visits[0])?.found.push({ flag, at: time });
    }
    return { id: row.studentId, name: row.name, points: row.points, state, works, running };
  });
}

export const foundIn = (work: Work) => work.flags.filter((at) => at !== null).length;
export const isDone = (work: Work) => work.flags.length > 0 && !work.flags.includes(null);
export const wrongIn = (work: Work) => work.visits.reduce((sum, visit) => sum + visit.wrong.length, 0);
export const copiedFrom = (work: Work) => work.visits.flatMap((visit) => visit.copied)[0]?.from;
export const spent = (visits: Visit[], now: number) => visits.reduce((sum, visit) => sum + Math.max(0, (visit.end ?? now) - visit.start), 0);

// "under 1 min", "38 min", "1 h 5 min".
export function shortTime(ms: number): string {
  const minutes = Math.round(ms / MINUTE);
  if (minutes < 1) {
    return 'under 1 min';
  }
  const rest = minutes % 60;
  return minutes < 60 ? `${minutes} min` : `${Math.floor(minutes / 60)} h${rest ? ` ${rest} min` : ''}`;
}

export function clock(at: number, seconds = false): string {
  return new Date(at).toLocaleTimeString('en-GB', { hour: '2-digit', minute: '2-digit', second: seconds ? '2-digit' : undefined });
}

// "20:41", or "25 Dec, 01:20" on another day than now.
export function dayAndClock(at: number, now: number): string {
  const day = new Date(at);
  return day.toDateString() === new Date(now).toDateString()
    ? clock(at)
    : `${day.toLocaleDateString('en-GB', { day: 'numeric', month: 'short' })}, ${clock(at)}`;
}

export const stopsIn = (student: Student, now: number) =>
  formatClock(Date.parse(student.state?.labStopsAt ?? '') - now) ?? 'a moment';

export function statusOf(student: Student, board: SessionBoard, now: number): Status {
  const { works, running, state } = student;
  const calm = (note: string, help = 0): Status => ({ note, tone: 'muted', help, stuck: false });
  const attention = (note: string, help = 3): Status => ({ note, tone: 'danger', help, stuck: false });
  const copied = [...works.values()].some(copiedFrom);

  if (board.session.status === 'Closed') {
    const done = [...works.values()].filter(isDone).length;
    return works.size ? calm(`${done} of ${count(board.rooms.length, 'room')}`) : attention('Never started a lab');
  }
  if (!works.size) {
    const late = now - Date.parse(board.session.openedAt ?? '') > START_MINUTES * MINUTE;
    return late ? attention('Has not started a lab') : calm('Has not started a lab', 1);
  }
  if (!running) {
    if (works.size === board.rooms.length) {
      return calm('Went through all rooms');
    }
    return state?.isIdle && state.lastActivityAt
      ? attention(`Nothing since ${clock(Date.parse(state.lastActivityAt))}`)
      : calm('No lab', copied ? 4 : 1);
  }
  if (isDone(running.work)) {
    return { note: `Solved, lab stops in ${stopsIn(student, now)}`, tone: 'success', help: 0, stuck: false };
  }
  const room = board.rooms[running.work.room];
  const time = spent([running.visit], now);
  const stuck = time > 2 * (USUAL_MINUTES[room.difficulty] ?? 14) * MINUTE && running.visit.wrong.length > STUCK_WRONG_FLAGS;
  return { note: `${room.title}, ${shortTime(time)}`, tone: stuck ? 'danger' : 'muted', help: copied ? 4 : stuck ? 2 : 0, stuck };
}

export interface RoomStats {
  room: BoardRoom;
  index: number;
  tried: number;
  solved: number;
  // Left without all the flags.
  left: number;
}

export function roomStats(rooms: BoardRoom[], students: Student[]): RoomStats[] {
  return rooms.map((room, index) => {
    const works = students.flatMap((student) => student.works.get(index) ?? []);
    return {
      room,
      index,
      tried: works.length,
      solved: works.filter(isDone).length,
      left: works.filter((work) => !isDone(work) && work.visits.every((visit) => visit.end !== null)).length,
    };
  });
}

// What a teacher should look at first: copied flags, a second device in an exam, who does nothing, who is stuck, rooms that many gave up.
export function alertsOf(board: SessionBoard, students: Student[], statuses: Map<string, Status>, now: number): Alert[] {
  const alerts: Alert[] = [];
  const first = students.reduce<Student | null>((best, student) => (student.points > (best?.points ?? 0) ? student : best), null);
  if (board.session.status === 'Closed' && first) {
    alerts.push({
      who: first.name, what: `First, with ${count(first.points, 'point')} and ${statuses.get(first.id)!.note}`, danger: false,
      open: { kind: 'student', id: first.id },
    });
  }
  for (const student of students) {
    for (const work of student.works.values()) {
      const from = copiedFrom(work);
      if (from) {
        alerts.push({
          who: student.name, what: `Sent a flag that belongs to ${from}, in ${board.rooms[work.room].title}`, danger: true,
          open: { kind: 'student', id: student.id, room: work.room },
        });
      }
    }
  }
  for (const student of students) {
    const times = student.state?.otherDevicesAt ?? [];
    if (times.length) {
      const last = dayAndClock(Date.parse(times.at(-1)!), now);
      alerts.push({
        who: student.name, what: `Signed in on another device ${times.length > 1 ? `${times.length} times, last ` : ''}at ${last}`, danger: true,
        open: { kind: 'student', id: student.id },
      });
    }
  }
  for (const student of students) {
    const status = statuses.get(student.id)!;
    if (status.help === 3) {
      alerts.push({ who: student.name, what: status.note, danger: true, open: { kind: 'student', id: student.id } });
    }
  }
  for (const student of students.filter((s) => statuses.get(s.id)!.stuck).slice(0, 2)) {
    const { work, visit } = student.running!;
    alerts.push({
      who: student.name, what: `Stuck in ${board.rooms[work.room].title}: ${shortTime(spent([visit], now))}, ${visit.wrong.length} wrong flags`,
      danger: true, open: { kind: 'student', id: student.id, room: work.room },
    });
  }
  const hard = roomStats(board.rooms, students).filter((stats) => stats.left >= 2).sort((a, b) => b.left / b.tried - a.left / a.tried);
  for (const { room, index, left, tried } of hard.slice(0, 2)) {
    alerts.push({
      who: room.title, what: `${left} of ${tried} students left this room without all its flags`, danger: false,
      open: { kind: 'room', room: index },
    });
  }
  return alerts.slice(0, 7);
}

// The hours above the lines, from the opening until now, in percent of that time.
export function ticks(start: number, now: number): { at: number; left: number }[] {
  const minutes = Math.max(1, (now - start) / MINUTE);
  const step = TICK_STEPS.find((s) => minutes / s <= 7) ?? Math.ceil(minutes / 1440 / 7) * 1440;
  const result: { at: number; left: number }[] = [];
  for (let t = 0; t < minutes - step / 2; t += step) {
    result.push({ at: start + t * MINUTE, left: (100 * t) / minutes });
  }
  return result;
}

export interface Block {
  key: string;
  room: number;
  css: string;
  part: string | null;
  left: number;
  width: string;
}

// The blocks of one student: one for each room, or, on the line of time, one for each lab, as wide as the time spent.
// The keys are the same in both, so the blocks move from one place to the other.
export function blocksOf(student: Student, rooms: number, byTime: { start: number; now: number } | null): Block[] {
  const share = 100 / rooms;
  return Array.from({ length: rooms }, (_, room) => {
    const work = student.works.get(room);
    const visits: (Visit | null)[] = work?.visits.length ? work.visits : [null];
    return visits.map((visit, i): Block => {
      const key = `${room}-${i}`;
      if (!byTime) {
        return { key, room, ...look(work, student.running?.work === work, work ? foundIn(work) : 0), left: room * share, width: `calc(${share}% - 2px)` };
      }
      if (!work || !visit) {
        return { key, room, css: 'cell away', part: null, left: room * share, width: `calc(${share}% - 2px)` };
      }
      const length = Math.max(1, byTime.now - byTime.start);
      const end = visit.end ?? byTime.now;
      // What was found until the end of this lab, not in a later one.
      const found = work.flags.filter((at) => at !== null && at <= end).length;
      return {
        key, room, ...look(work, visit.end === null, found),
        left: Math.max(0, (100 * (visit.start - byTime.start)) / length),
        width: `max(3px, calc(${(100 * spent([visit], byTime.now)) / length}% - 1px))`,
      };
    });
  }).flat();
}

function look(work: Work | undefined, now: boolean, found: number): { css: string; part: string | null } {
  if (!work) {
    return { css: 'cell', part: null };
  }
  const total = work.flags.length;
  const kind = copiedFrom(work) ? 'copied' : found >= total && total ? 'solved' : found ? 'some' : 'tried';
  return { css: `cell ${kind}${now ? ' now' : ''}`, part: kind === 'some' ? `${Math.round((100 * found) / total)}%` : null };
}

// ---- the time of the labs ----

// The labs that can still need time: a solved one only waits to stop.
export function labsAtWork(students: Student[]): { student: Student; lab: RunningLab }[] {
  return students.flatMap((student) => (student.state?.labs ?? []).filter((lab) => !lab.stopsEarly).map((lab) => ({ student, lab })))
    .sort((a, b) => Date.parse(a.lab.stopsAt) - Date.parse(b.lab.stopsAt));
}

// ---- the log ----

const LOG_TEXT: Record<LogEntry['type'], string> = {
  LabStarted: 'Started the lab',
  LabStopped: 'Lab stopped',
  WrongFlag: 'Wrong flag',
  FlagFound: 'Found',
  RoomCompleted: 'Completed the room',
  ForeignFlag: 'Sent a flag that belongs to',
  DesktopStarted: 'Started Kali',
  ScreenWatched: 'You watched the screen',
  OtherDevice: 'Signed in on another device',
  TimeAdded: 'Added time to the lab:',
};

export const logText = (entry: LogEntry) => (entry.detail ? `${LOG_TEXT[entry.type]} ${entry.detail}` : LOG_TEXT[entry.type]);

// The colour of an event: a class of styles.scss.
export const logTone = (type: LogEntry['type']) =>
  type === 'ForeignFlag' || type === 'OtherDevice' ? 'error' : type === 'FlagFound' || type === 'RoomCompleted' ? 'success' : type === 'WrongFlag' ? 'muted' : '';

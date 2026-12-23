import { BoardRoom, FoundFlag, SessionBoard } from '../../core/api/session.model';

const MINUTE = 60_000;
const DAY = 24 * 60;
const STEPS = [1, 2, 5, 10, 15, 20, 30, 60, 120, 240, 480, 720, DAY];
// Marks closer than this, in percent of the axis, would cover each other. The small ones have no number in them.
const MIN_GAP = 4;
const SMALL_GAP = 1;

// The lesson from left to right, in milliseconds.
export interface Axis {
  start: number;
  end: number;
}

export interface Mark {
  left: number;
  number: number;
  room: number;
  flag: string;
  at: string;
  small: boolean;
}

export interface LegendRoom {
  title: string;
  flags: { number: number; title: string }[];
}

// Null while the session has not opened. The axis reaches the end of the student with the most extra time.
export function axisOf(board: SessionBoard): Axis | null {
  const { openedAt, endsAt } = board.session;
  if (!openedAt || !endsAt) {
    return null;
  }
  const start = Date.parse(openedAt);
  const extra = Math.max(0, ...board.students.map((s) => s.extraMinutes));
  const end = board.closedAt ? Date.parse(board.closedAt) : Date.parse(endsAt) + extra * MINUTE;
  return { start, end: Math.max(end, start + MINUTE) };
}

export function position(axis: Axis, at: number): number {
  return Math.min(100, Math.max(0, ((at - axis.start) / (axis.end - axis.start)) * 100));
}

// The start, a few round steps after it, and the end.
export function ticks(axis: Axis): { at: number; left: number }[] {
  const minutes = (axis.end - axis.start) / MINUTE;
  const step = (STEPS.find((s) => minutes / s <= 6) ?? Math.ceil(minutes / DAY / 6) * DAY) * MINUTE;
  const times: number[] = [];
  for (let at = axis.start; at < axis.end - step * 0.6; at += step) {
    times.push(at);
  }
  return [...times, axis.end].map((at) => ({ at, left: position(axis, at) }));
}

// Flags are numbered through all the rooms, so a number means one flag only.
export function legend(rooms: BoardRoom[]): LegendRoom[] {
  let number = 0;
  return rooms.map((room) => ({ title: room.title, flags: room.flags.map((title) => ({ number: ++number, title })) }));
}

// Flags found at almost the same time are moved apart: to the left first, so none passes the current moment.
// When a student found too many for the space, all of them become small and may touch.
export function marks(axis: Axis, found: FoundFlag[], rooms: LegendRoom[]): Mark[] {
  const apart = found.length - 1;
  const last = Math.max(0, ...found.map((f) => position(axis, Date.parse(f.at))));
  const small = apart * MIN_GAP > Math.max(20, last);
  const gap = small ? Math.min(SMALL_GAP, last / apart) : MIN_GAP;
  const result = found.map(({ room, flag, at }) => {
    const { number, title } = rooms[room].flags[flag];
    return { left: position(axis, Date.parse(at)), number, room, flag: title, at, small };
  });
  for (let i = result.length - 2; i >= 0; i--) {
    result[i].left = Math.min(result[i].left, result[i + 1].left - gap);
  }
  for (let i = 0; i < result.length; i++) {
    result[i].left = Math.max(result[i].left, i === 0 ? 0 : result[i - 1].left + gap);
  }
  return result;
}

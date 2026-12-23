import { SessionBoard } from '../../core/api/session.model';
import { Axis, axisOf, legend, marks, position, ticks } from './timeline';

const at = (minute: number) => new Date(Date.UTC(2026, 11, 23, 4, 18) + minute * 60_000).toISOString();
const axis: Axis = { start: Date.parse(at(0)), end: Date.parse(at(50)) };
const rooms = legend([
  { slug: 'sally', title: 'Sally', difficulty: 'Medium', needsKali: false, points: 40, flags: ['Old history', 'Behind the counter', 'Members only'] },
  { slug: 'pad', title: 'PwnPad', difficulty: 'Easy', needsKali: false, points: 25, flags: ['The note'] },
]);

function board(changes: Partial<SessionBoard>, extraMinutes = 0): SessionBoard {
  return { session: { openedAt: at(0), endsAt: at(50) }, closedAt: null, students: [{ extraMinutes }], ...changes } as unknown as SessionBoard;
}

describe('timeline', () => {
  it('runs from the opening to the end, with the extra time of a student', () => {
    expect(axisOf(board({}))).toEqual(axis);
    expect(axisOf(board({}, 10))!.end).toBe(Date.parse(at(60)));
    expect(axisOf(board({ closedAt: at(20) }, 10))!.end).toBe(Date.parse(at(20)));
    expect(axisOf({ session: { openedAt: null, endsAt: null } } as SessionBoard)).toBeNull();
  });

  it('puts a moment on the axis, and never outside it', () => {
    expect(position(axis, Date.parse(at(25)))).toBe(50);
    expect(position(axis, Date.parse(at(-5)))).toBe(0);
    expect(position(axis, Date.parse(at(70)))).toBe(100);
  });

  it('has ticks at round steps, the last one at the end', () => {
    const minutes = (end: number) => ticks({ ...axis, end: Date.parse(at(end)) }).map((t) => (t.at - axis.start) / 60_000);
    expect(minutes(50)).toEqual([0, 10, 20, 30, 40, 50]);
    expect(minutes(55)).toEqual([0, 10, 20, 30, 40, 55]);
    expect(minutes(5)).toEqual([0, 1, 2, 3, 4, 5]);
    expect(minutes(1440)).toEqual([0, 240, 480, 720, 960, 1200, 1440]);
    for (const days of [3, 10, 45]) {
      expect(minutes(days * 1440).length).toBeLessThanOrEqual(7);
    }
  });

  it('numbers the flags through all the rooms', () => {
    expect(rooms[1].flags).toEqual([{ number: 4, title: 'The note' }]);
  });

  it('places each flag at the time it was found', () => {
    const result = marks(axis, [{ room: 0, flag: 1, at: at(10) }, { room: 1, flag: 0, at: at(30) }], rooms);
    expect(result.map((m) => [m.number, m.left, m.flag])).toEqual([[2, 20, 'Behind the counter'], [4, 60, 'The note']]);
  });

  it('makes the flags small when there are too many, and none passes the moment of the last one', () => {
    const many = legend(Array.from({ length: 52 }, (_, i) => ({ slug: `r${i}`, difficulty: 'Easy', needsKali: false, title: `Room ${i}`, points: 10, flags: ['a', 'b'] })));
    const found = many.flatMap((_, room) => [0, 1].map((flag) => ({ room, flag, at: at(2 + room * 0.3) })));

    const result = marks(axis, found, many);

    expect(result.length).toBe(104);
    expect(result.every((m) => m.small)).toBe(true);
    expect(result[0].left).toBeGreaterThanOrEqual(0);
    expect(Math.max(...result.map((m) => m.left))).toBeCloseTo(position(axis, Date.parse(found[103].at)), 5);
    expect(marks(axis, found.slice(0, 5), many).some((m) => m.small)).toBe(false);
  });

  it('moves apart flags found together, keeping the last in place and all on the axis', () => {
    const together = (minute: number) => marks(axis, [0, 1, 2].map((flag) => ({ room: 0, flag, at: at(minute) })), rooms).map((m) => m.left);

    const later = together(25);
    expect(later[2]).toBe(50);
    expect(later[1] - later[0]).toBeGreaterThan(3);
    expect(later[2] - later[1]).toBeGreaterThan(3);

    const first = together(0);
    expect(first[0]).toBe(0);
    expect(first[2] - first[1]).toBeGreaterThan(3);
  });
});

import { SessionBoard } from '../../core/api/session.model';
import { alertsOf, blocksOf, readStudents, roomStats, shortTime, statusOf, ticks } from './board';

const START = Date.UTC(2026, 11, 24, 10, 0);
const at = (minute: number) => new Date(START + minute * 60_000).toISOString();
const now = START + 60 * 60_000;

const visit = (room: number, start: number, end: number | null, wrong: number[] = [], from?: string) => ({
  room, startedAt: at(start), endedAt: end === null ? null : at(end), wrongAt: wrong.map(at), copied: from ? [{ at: at(start), from }] : [],
});
const state = (studentId: string, visits: ReturnType<typeof visit>[], found: [number, number, number][] = [], more = {}) => ({
  studentId, visits, found: found.map(([room, flag, minute]) => ({ room, flag, at: at(minute) })),
  isIdle: false, lastActivityAt: null, labStopsAt: null, extraMinutes: 0, hasScreen: false, otherDevicesAt: [], labs: [], ...more,
});

function board(status: string, students: ReturnType<typeof state>[]): SessionBoard {
  return {
    session: { status, openedAt: at(0), endsAt: at(120) },
    rooms: [
      { slug: 'a', title: 'Alpha', difficulty: 'Easy', points: 20, needsKali: false, flags: ['One'] },
      { slug: 'b', title: 'Beta', difficulty: 'Medium', points: 40, needsKali: true, flags: ['One', 'Two'] },
    ],
    rows: students.map((s, i) => ({ studentId: s.studentId, name: s.studentId, points: 100 - i, found: [] })),
    students,
  } as unknown as SessionBoard;
}

const read = (b: SessionBoard) => {
  const students = readStudents(b);
  return { students, statuses: new Map(students.map((s) => [s.id, statusOf(s, b, now)])) };
};

describe('board', () => {
  it('says what each student does now', () => {
    const { statuses } = read(board('Open', [
      state('works', [visit(0, 1, 9), visit(1, 40, null)], [[0, 0, 8]]),
      state('stuck', [visit(1, 20, null, [25, 30, 35])]),
      state('solved', [visit(0, 50, null)], [[0, 0, 59]], { labStopsAt: at(64) }),
      state('idle', [visit(0, 1, 9)], [], { isIdle: true, lastActivityAt: at(9) }),
      state('absent', []),
    ]));
    expect([...statuses.values()].map((s) => s.note)).toEqual([
      'Beta, 20 min', 'Beta, 40 min', 'Solved, lab stops in 4:00', expect.stringMatching(/^Nothing since \d\d:09$/), 'Has not started a lab',
    ]);
    expect([...statuses.values()].map((s) => s.tone)).toEqual(['muted', 'danger', 'success', 'danger', 'danger']);
  });

  it('does not call anybody late in the first minutes', () => {
    const b = board('Open', [state('absent', [])]);
    expect(statusOf(readStudents(b)[0], b, START + 2 * 60_000).tone).toBe('muted');
  });

  it('puts copied flags first, then who does nothing, who is stuck and the rooms that were given up', () => {
    const b = board('Open', [
      state('stuck', [visit(1, 20, null, [25, 30, 35])]),
      state('absent', []),
      state('copied', [visit(1, 1, 5, [], 'works')]),
      state('works', [visit(1, 5, 9)]),
    ]);
    const { students, statuses } = read(b);
    const alerts = alertsOf(b, students, statuses, now);
    expect(alerts.map((a) => a.who)).toEqual(['copied', 'absent', 'stuck', 'Beta']);
    expect(alerts[0].what).toBe('Sent a flag that belongs to works, in Beta');
    expect(alerts[0].open).toEqual({ kind: 'student', id: 'copied', room: 1 });
    expect(alerts[3].what).toBe('2 of 3 students left this room without all its flags');
  });

  it('tells who signed in on another device in an exam, under the copied flags', () => {
    const b = board('Open', [
      state('once', [visit(0, 50, null)], [], { otherDevicesAt: [at(20)] }),
      state('often', [visit(0, 50, null)], [], { otherDevicesAt: [at(20), at(45)] }),
      state('copied', [visit(1, 1, 5, [], 'once')]),
      state('works', [visit(0, 50, null)]),
    ]);
    const { students, statuses } = read(b);
    const alerts = alertsOf(b, students, statuses, now);
    expect(alerts.map((a) => a.who)).toEqual(['copied', 'once', 'often']);
    expect(alerts[1]).toMatchObject({ danger: true, open: { kind: 'student', id: 'once' } });
    expect(alerts[1].what).toMatch(/^Signed in on another device at \d\d:20$/);
    expect(alerts[2].what).toMatch(/^Signed in on another device 2 times, last at \d\d:45$/);
  });

  it('counts who tried and who solved each room', () => {
    const { students } = read(board('Closed', [
      state('a', [visit(0, 1, 9), visit(1, 10, 20)], [[0, 0, 8], [1, 0, 12]]), state('b', [visit(0, 1, 9)]),
    ]));
    expect(roomStats(board('Closed', []).rooms, students).map(({ tried, solved, left }) => [tried, solved, left])).toEqual([[2, 1, 1], [1, 0, 1]]);
  });

  it('draws one block for each room, and on the line of time one for each lab', () => {
    // Beta in two labs: a flag in the first, the other one in the second.
    const { students } = read(board('Open', [state('a', [visit(1, 0, 15), visit(1, 30, null)], [[1, 0, 10], [1, 1, 50]])]));

    const byRoom = blocksOf(students[0], 2, null);
    expect(byRoom.map((b) => [b.key, b.css, b.left])).toEqual([['0-0', 'cell', 0], ['1-0', 'cell solved now', 50], ['1-1', 'cell solved now', 50]]);

    const byTime = blocksOf(students[0], 2, { start: START, now });
    expect(byTime.map((b) => b.key)).toEqual(byRoom.map((b) => b.key));
    expect(byTime[0].css).toBe('cell away');
    expect(byTime[1]).toMatchObject({ css: 'cell some', part: '50%', left: 0, width: 'max(3px, calc(25% - 1px))' });
    expect(byTime[2]).toMatchObject({ css: 'cell solved now', left: 50 });
  });

  it('has at most eight hours above the line, whatever the length', () => {
    for (const minutes of [1, 38, 333, 1720, 30 * 1440]) {
      const result = ticks(START, START + minutes * 60_000);
      expect(result[0].left).toBe(0);
      expect(result.length).toBeLessThanOrEqual(8);
      expect(result.at(-1)!.left).toBeLessThan(100);
    }
  });

  it('writes short times', () => {
    expect([0.2, 38, 60, 65].map((m) => shortTime(m * 60_000))).toEqual(['under 1 min', '38 min', '1 h', '1 h 5 min']);
  });
});

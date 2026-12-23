import { StudentRoom } from '../core/api/session.model';
import { cellOf, flagCells } from './cells';
import { nextRoom, pointsOf, progressText } from './session-rooms';

const room = (slug: string, foundFlags: number, totalFlags: number, tried = foundFlags > 0): StudentRoom => ({
  slug, title: slug, category: 'Web', difficulty: 'Easy', points: 40, foundFlags, totalFlags, needsKali: false, tried,
});

describe('the rooms of a session', () => {
  it('a block fills with the flags of its room', () => {
    expect(cellOf(0, 3, false)).toEqual({ css: 'cell', part: null });
    expect(cellOf(0, 3, true)).toEqual({ css: 'cell tried', part: null });
    expect(cellOf(1, 3, true, true)).toEqual({ css: 'cell some now', part: '33%' });
    expect(cellOf(3, 3, true)).toEqual({ css: 'cell solved', part: null });
    expect(flagCells(1, 2)).toEqual(['cell solved', 'cell tried']);
  });

  it('counts rooms, flags and points', () => {
    const rooms = [room('a', 2, 2), room('b', 1, 3), room('c', 0, 1)];
    expect(progressText({ rooms })).toBe('1 of 3 rooms solved, 3 of 6 flags');
    expect(pointsOf(rooms)).toBe(53);
  });

  it('goes on with the running lab, then with what was started, then with the first new room', () => {
    const rooms = [room('a', 1, 1), room('b', 0, 1), room('c', 1, 2)];
    expect(nextRoom(rooms, 'b')?.label).toBe('Go on with b');
    expect(nextRoom(rooms, null)?.label).toBe('Go on with c');
    expect(nextRoom([room('a', 1, 1), room('b', 0, 1)], null)?.label).toBe('Start with b');
    expect(nextRoom([room('a', 1, 1)], null)).toBeNull();
  });
});

import { StudentRoom, StudentSession } from '../core/api/session.model';
import { count } from './cells';

export const isSolved = (room: StudentRoom) => room.foundFlags >= room.totalFlags;
export const isStarted = (room: StudentRoom) => room.tried || room.foundFlags > 0;

// In the same way as the server: a room gives its points in proportion to the flags found.
export function pointsOf(rooms: StudentRoom[]): number {
  return rooms.reduce((sum, r) => sum + (r.totalFlags ? Math.floor((r.points * r.foundFlags) / r.totalFlags) : 0), 0);
}

export function progressText({ rooms }: Pick<StudentSession, 'rooms'>): string {
  const sum = (pick: (room: StudentRoom) => number) => rooms.reduce((n, room) => n + pick(room), 0);
  return `${rooms.filter(isSolved).length} of ${count(rooms.length, 'room')} solved, ` +
    `${sum((r) => r.foundFlags)} of ${count(sum((r) => r.totalFlags), 'flag')}`;
}

// What the student does next: the room whose lab runs, then one with some flags, one that was tried, the first new one.
export function nextRoom(rooms: StudentRoom[], running: string | null): { room: StudentRoom; label: string } | null {
  const left = rooms.filter((room) => !isSolved(room));
  const started = rooms.find((room) => room.slug === running) ?? left.find((room) => room.foundFlags > 0) ?? left.find(isStarted);
  const room = started ?? left[0];
  return room ? { room, label: `${started ? 'Go on with' : 'Start with'} ${room.title}` } : null;
}

import { Room } from '../core/api/room.model';

export interface Memory {
  // What is really used; the limit where nobody measured it.
  usual: number;
  most: number;
}

export function megabytes(mb: number): string {
  return mb < 1000 ? `${Math.round(mb)} MB` : `${(mb / 1024).toFixed(1)} GB`;
}

// 8 GB, 15.4 GB, 513 GB.
export function gigabytes(mb: number): string {
  return `${(mb / 1024).toFixed(mb < 100 * 1024 ? 1 : 0).replace(/\.0$/, '')} GB`;
}

// For each student: two of them share the lab of a duel.
export function memoryOf(room: Pick<Room, 'resources' | 'players'>): Memory | null {
  if (!room.resources) {
    return null;
  }
  const { memoryMb, maxMemoryMb } = room.resources;
  const players = room.players ?? 1;
  return { usual: (memoryMb ?? maxMemoryMb) / players, most: maxMemoryMb / players };
}

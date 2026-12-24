import { Room } from '../core/api/room.model';
import { megabytes, memoryOf } from './room-memory';

const room = (memoryMb: number | null, maxMemoryMb: number, players = 1) => ({ players, resources: { memoryMb, maxMemoryMb, maxCpu: 0.5 } }) as Room;

describe('room memory', () => {
  it('is counted for each student, so a duel is shared by two', () => {
    expect(memoryOf(room(90, 384, 2))).toEqual({ usual: 45, most: 192 });
  });

  it('is the limit where nobody measured the room, and nothing where the server does not say', () => {
    expect(memoryOf(room(null, 128))).toEqual({ usual: 128, most: 128 });
    expect(memoryOf({} as Room)).toBeNull();
  });

  it('is written in MB, and in GB when there is a lot of it', () => {
    expect(megabytes(28.6)).toBe('29 MB');
    expect(megabytes(3100)).toBe('3.0 GB');
  });
});

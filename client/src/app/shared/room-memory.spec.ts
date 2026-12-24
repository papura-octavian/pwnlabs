import { Room } from '../core/api/room.model';
import { megabytes, memoryOf, memoryOfClass } from './room-memory';

const room = (memoryMb: number | null, maxMemoryMb: number, players = 1) => ({ players, resources: { memoryMb, maxMemoryMb, maxCpu: 0.5 } }) as Room;
const SERVER = { memoryMb: 16000, labLimit: 10, desktopLimit: 6, desktopMemoryMb: 700, desktopMaxMemoryMb: 2048 };

describe('room memory', () => {
  it('is counted for each student, so a duel is shared by two', () => {
    expect(memoryOf(room(90, 384, 2))).toEqual({ usual: 45, most: 192 });
  });

  it('is the limit where nobody measured the room, and nothing where the server does not say', () => {
    expect(memoryOf(room(null, 128))).toEqual({ usual: 128, most: 128 });
    expect(memoryOf({} as Room)).toBeNull();
  });

  it('of a class is that of the hungriest room, once for each student', () => {
    expect(memoryOfClass([room(30, 128), room(155, 512)], 20, null)).toEqual({ usual: 3100, most: 10240 });
    expect(memoryOfClass([], 20, null)).toEqual({ usual: 0, most: 0 });
  });

  it('counts only as many Kali desktops as the server allows', () => {
    expect(memoryOfClass([room(30, 128)], 20, SERVER)).toEqual({ usual: 600 + 6 * 700, most: 2560 + 6 * 2048 });
    expect(memoryOfClass([room(30, 128)], 2, SERVER)).toEqual({ usual: 60 + 2 * 700, most: 256 + 2 * 2048 });
  });

  it('is written in MB, and in GB when there is a lot of it', () => {
    expect(megabytes(28.6)).toBe('29 MB');
    expect(megabytes(3100)).toBe('3.0 GB');
  });
});

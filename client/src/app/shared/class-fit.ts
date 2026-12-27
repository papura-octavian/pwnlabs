import { Room, Server } from '../core/api/room.model';
import { megabytes, memoryOf } from './room-memory';

export interface ClassFit {
  // How many of the students can work at the same time.
  fits: number;
  needMb: number;
  labs: number;
  // What to say when not everybody fits.
  advice: string;
  // Everybody fits once Kali is turned off.
  fitsWithoutKali: boolean;
}

// Does a class fit on the server in the worst case: everybody keeps the heaviest of these rooms open, as many as they may?
export function fitOf(rooms: Pick<Room, 'resources' | 'players'>[], students: number, withKali: boolean, server: Server): ClassFit {
  const open = rooms.map((room) => memoryOf(room)?.usual ?? 0).sort((a, b) => b - a).slice(0, server.labsEach);
  const each = open.reduce((sum, mb) => sum + mb, 0) + (withKali ? server.desktopMemoryMb : 0);
  const needMb = each * students;
  // The two players of a duel share its memory, but each of them takes a place.
  const labs = students * open.length;

  const limits = [
    { most: each ? Math.floor(server.memoryMb / each) : students, advice: `They would need ${megabytes(needMb)} of memory, and the labs of your server may use ${megabytes(server.memoryMb)}.` },
    { most: Math.floor(server.labLimit / Math.max(1, open.length)), advice: `Your server allows ${server.labLimit} labs at the same time.` },
  ];
  if (withKali) {
    limits.push({ most: server.desktopLimit, advice: `Your server allows ${server.desktopLimit} Kali at the same time.` });
  }
  const tightest = limits.reduce((a, b) => (b.most < a.most ? b : a));
  const fits = Math.min(students, tightest.most);
  if (fits >= students) {
    return { fits, needMb, labs, advice: '', fitsWithoutKali: false };
  }
  const alone = withKali && fitOf(rooms, students, false, server).fits >= students;
  return { fits, needMb, labs, fitsWithoutKali: alone, advice: `${tightest.advice} ${alone ? `If they use their own Kali, all ${students} fit.` : 'Split the class into smaller groups.'}` };
}

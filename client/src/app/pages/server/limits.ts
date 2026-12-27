import { ServerDetails } from '../../core/api/server.model';
import { gigabytes } from '../../shared/room-memory';

export interface Choice {
  memoryGb: number;
  // Null when pwnlabs chooses.
  labs: number | null;
  desktops: number | null;
  // Labs one student may keep open.
  each: number;
}

export interface Limits {
  labs: number;
  desktops: number;
  // How many students those labs are for, and how many really fit in the memory in the worst case.
  students: number;
  labsFit: number;
  desktopsFit: number;
  // What to say when the owner asks for more than fits.
  problem: string;
  // One student in the worst case, without Kali: the heaviest rooms open together.
  worstMb: number;
}

// The same sums as ServerCapacity on the server, so the page answers while the bar moves.
export function limitsOf(server: ServerDetails, choice: Choice): Limits {
  const memoryMb = choice.memoryGb * 1024;
  const { each } = choice;
  const rooms = server.heaviestRooms.slice(0, each);
  const worstMb = rooms.length ? rooms.reduce((sum, room) => sum + room.memoryMb, 0) : server.studentMb * each;
  const eachWithKali = worstMb + server.desktopMb;
  const inBrowser = Math.floor(memoryMb / worstMb);
  const withKali = Math.floor(memoryMb / eachWithKali);

  const labs = choice.labs ?? Math.max(1, Math.min(inBrowser, server.mostLabs)) * each;
  const students = Math.max(1, Math.floor(labs / each));
  const desktops = server.mostDesktops === 0 ? 0 : (choice.desktops ?? Math.min(withKali, students, server.mostDesktops));

  const tooMany = (n: number, what: string, mb: number, fit: number) =>
    `${n} ${what} need ${gigabytes(n * mb)}, but the labs may use ${choice.memoryGb} GB. ${fit} fit.`;
  return {
    labs, desktops, students, worstMb,
    labsFit: Math.min(students, inBrowser),
    desktopsFit: Math.min(desktops, withKali),
    problem: desktops > withKali ? tooMany(desktops, 'Kali', eachWithKali, withKali)
      : students > inBrowser && choice.labs !== null ? tooMany(students, each === 1 ? 'labs' : 'students', worstMb, inBrowser) : '',
  };
}

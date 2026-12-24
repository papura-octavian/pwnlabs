import { ServerDetails } from '../../core/api/server.model';
import { gigabytes } from '../../shared/room-memory';

export interface Choice {
  memoryGb: number;
  // Null when pwnlabs chooses.
  labs: number | null;
  desktops: number | null;
}

export interface Limits {
  labs: number;
  desktops: number;
  // How many students really fit in the memory, each in the heaviest room.
  labsFit: number;
  desktopsFit: number;
  // What to say when the owner asks for more than fits.
  problem: string;
}

// The same sums as ServerCapacity on the server, so the page answers while the bar moves.
export function limitsOf(server: ServerDetails, choice: Choice): Limits {
  const memoryMb = choice.memoryGb * 1024;
  const eachWithKali = server.studentMb + server.desktopMb;
  const inBrowser = Math.floor(memoryMb / server.studentMb);
  const withKali = Math.floor(memoryMb / eachWithKali);

  const labs = choice.labs ?? Math.max(1, Math.min(inBrowser, server.mostLabs));
  const desktops = server.mostDesktops === 0 ? 0 : (choice.desktops ?? Math.min(withKali, labs, server.mostDesktops));

  const tooMany = (n: number, what: string, each: number, fit: number) =>
    `${n} ${what} need ${gigabytes(n * each)}, but the labs may use ${choice.memoryGb} GB. ${fit} fit.`;
  return {
    labs, desktops,
    labsFit: Math.min(labs, inBrowser),
    desktopsFit: Math.min(desktops, withKali),
    problem: desktops > withKali ? tooMany(desktops, 'Kali', eachWithKali, withKali)
      : labs > inBrowser && choice.labs !== null ? tooMany(labs, 'labs', server.studentMb, inBrowser) : '',
  };
}

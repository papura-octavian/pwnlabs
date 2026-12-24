import { Server } from '../core/api/room.model';
import { fitOf } from './class-fit';

const server: Server = { memoryMb: 32 * 1024, labLimit: 100, desktopLimit: 19, desktopMemoryMb: 1300, desktopMaxMemoryMb: 2048 };
const room = { players: 1, resources: { memoryMb: 156, maxMemoryMb: 640, maxCpu: 2.5 } };

describe('fitOf', () => {
  it('says nothing when everybody fits', () => {
    expect(fitOf(room, 30, false, server)).toEqual({ fits: 30, needMb: 4680, labs: 30, advice: '', fitsWithoutKali: false });
  });

  it('names the tightest limit, and own Kali machines when they help', () => {
    const fit = fitOf(room, 30, true, server);
    expect(fit.fits).toBe(19);
    expect(fit.fitsWithoutKali).toBe(true);
    expect(fit.advice).toBe('Your server allows 19 Kali at the same time. If they use their own Kali, all 30 fit.');
    expect(fitOf(room, 30, true, { ...server, memoryMb: 10000 })).toMatchObject({ fits: 6 });
    expect(fitOf(room, 30, false, { ...server, labLimit: 10 })).toMatchObject({ fits: 10, advice: 'Your server allows 10 labs at the same time. Split the class into smaller groups.' });
  });

  it('counts half of the memory and a whole place for each player of a duel', () => {
    expect(fitOf({ ...room, players: 2 }, 30, false, { ...server, labLimit: 15 })).toMatchObject({ fits: 15, labs: 30, needMb: 2340 });
  });
});

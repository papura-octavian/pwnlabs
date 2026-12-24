// The class that the pictures of the guide show.
export const NAMES = ['Marin Ana', 'Ilie Bogdan', 'Popa Clara', 'Dinu Dan', 'Stan Elena', 'Radu Felix', 'Toma Greta', 'Vlad Horia'];

// A room of the demo board: solved, some flags, tried, works here now, a copied flag, or not started.
export type Mark = 's' | 'p' | 't' | 'n' | 'x' | '.';

const LOOK: Record<Mark, { css: string; part?: string }> = {
  s: { css: 'cell solved' }, p: { css: 'cell some' }, t: { css: 'cell tried' }, n: { css: 'cell some now', part: '33%' }, x: { css: 'cell copied' }, '.': { css: 'cell' },
};

export const lookOf = (mark: Mark) => LOOK[mark];

export const readBoard = (lines: string[]) => lines.map((line, i) => ({ name: NAMES[i], marks: [...line] as Mark[] }));

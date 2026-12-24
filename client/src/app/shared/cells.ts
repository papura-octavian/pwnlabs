// A room drawn as a block: the classes are those of .cell in styles.scss.
export interface Cell {
  css: string;
  // How much of the block is full, when only some flags were found.
  part: string | null;
}

export function cellOf(found: number, total: number, tried: boolean, now = false): Cell {
  const kind = total > 0 && found >= total ? 'solved' : found > 0 ? 'some' : tried || now ? 'tried' : '';
  return {
    css: ['cell', kind, now ? 'now' : ''].filter(Boolean).join(' '),
    part: kind === 'some' ? `${Math.round((100 * found) / total)}%` : null,
  };
}

// One small block for each flag of a room: the found ones are full.
export function flagCells(found: number, total: number): string[] {
  return Array.from({ length: total }, (_, i) => (i < found ? 'cell solved' : 'cell tried'));
}

export function count(n: number, one: string, many = `${one}s`): string {
  return `${n} ${n === 1 ? one : many}`;
}

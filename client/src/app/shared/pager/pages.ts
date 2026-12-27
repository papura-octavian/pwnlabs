import { ParamMap } from '@angular/router';

// How many rooms a page may show; ALL puts everything on one page.
export const ALL = 0;
export const SIZES = [12, 24, 48, ALL];
const USUAL = 24;
// More numbers than this are cut in the middle.
const MOST_NUMBERS = 7;

export interface Page {
  // Counted from 0.
  page: number;
  many: number;
  // The part of the list, for slice().
  from: number;
  to: number;
}

export function pageOf(total: number, size: number, wanted: number): Page {
  const each = size === ALL ? Math.max(1, total) : size;
  const many = Math.max(1, Math.ceil(total / each));
  const page = Math.min(wanted, many - 1);
  return { page, many, from: page * each, to: Math.min(total, (page + 1) * each) };
}

// The pages to show as numbers; null stands for the ones left out.
export function numbersOf(page: number, many: number): (number | null)[] {
  const range = (from: number, to: number) => Array.from({ length: to - from + 1 }, (_, i) => from + i);
  if (many <= MOST_NUMBERS) {
    return range(0, many - 1);
  }
  if (page < 4) {
    return [...range(0, 4), null, many - 1];
  }
  return page > many - 5 ? [0, null, ...range(many - 5, many - 1)] : [0, null, ...range(page - 1, page + 1), null, many - 1];
}

// ---- in the address, so Back and the links of the menu come to the same page ----

export const viewParams = (size: number, page: number) => ({
  per: size === USUAL ? null : size === ALL ? 'all' : size,
  page: page ? page + 1 : null,
});

export function readSize(params: ParamMap): number {
  const size = params.get('per') === 'all' ? ALL : Number(params.get('per') || USUAL);
  return SIZES.includes(size) ? size : USUAL;
}

export const readPage = (params: ParamMap) => Math.max(0, Math.floor(Number(params.get('page')) || 1) - 1);

import { convertToParamMap } from '@angular/router';
import { ALL, numbersOf, pageOf, readPage, readSize, viewParams } from './pages';

describe('pages of a list', () => {
  it('cuts out one page, and the last one when there are fewer pages now', () => {
    expect(pageOf(63, 24, 0)).toEqual({ page: 0, many: 3, from: 0, to: 24 });
    expect(pageOf(63, 24, 2)).toEqual({ page: 2, many: 3, from: 48, to: 63 });
    expect(pageOf(30, 24, 2)).toEqual({ page: 1, many: 2, from: 24, to: 30 });
    expect(pageOf(63, ALL, 0)).toEqual({ page: 0, many: 1, from: 0, to: 63 });
    expect(pageOf(0, 24, 0)).toEqual({ page: 0, many: 1, from: 0, to: 0 });
  });

  it('shows at most seven places, always as many, so Next stays where it is', () => {
    expect(numbersOf(0, 3)).toEqual([0, 1, 2]);
    expect(numbersOf(0, 84)).toEqual([0, 1, 2, 3, 4, null, 83]);
    expect(numbersOf(3, 84)).toEqual([0, 1, 2, 3, 4, null, 83]);
    expect(numbersOf(40, 84)).toEqual([0, null, 39, 40, 41, null, 83]);
    expect(numbersOf(80, 84)).toEqual([0, null, 79, 80, 81, 82, 83]);
  });

  it('keeps the size and the page in the address, only when they are not the usual ones', () => {
    expect(viewParams(24, 0)).toEqual({ per: null, page: null });
    expect(viewParams(ALL, 2)).toEqual({ per: 'all', page: 3 });
    const read = (params: Record<string, string>) => [readSize(convertToParamMap(params)), readPage(convertToParamMap(params))];
    expect(read({})).toEqual([24, 0]);
    expect(read({ per: 'all', page: '3' })).toEqual([ALL, 2]);
    expect(read({ per: '13', page: '-4' })).toEqual([24, 0]);
  });
});

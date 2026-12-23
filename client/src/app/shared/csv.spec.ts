import { toCsv } from './csv';

describe('toCsv', () => {
  it('quotes separators and quotes', () => {
    expect(toCsv([['Pop, Ana', 'say "hi"', 3]])).toBe('"Pop, Ana","say ""hi""",3\r\n');
  });

  it('does not let a name run as a formula', () => {
    expect(toCsv([['=1+1', -5]])).toBe("'=1+1,-5\r\n");
  });
});

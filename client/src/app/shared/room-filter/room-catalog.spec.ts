import { Room } from '../../core/api/room.model';
import { complete, completions, countWord, findRooms, putWord, readLine, vocabulary } from './room-catalog';

describe('room words', () => {
  const room = (slug: string, category: string, topic: string | null, difficulty: string, extra: Partial<Room> = {}): Room => ({
    slug, title: slug, description: '', category, topic, difficulty, points: 20, ...extra,
  });
  const rooms = [
    room('old-notes', 'Pwn', 'Stack overflow', 'Hard', { needsKali: true, title: 'Old Notes' }),
    room('duel', 'Web', 'XSS', 'Medium', { players: 2 }),
    room('locks', 'Ai', 'Prompt injection', 'Easy', { usesAi: true }),
    room('shop', 'Web', 'SQL injection', 'Easy', { title: 'Night Shop' }),
    room('badge', 'Web', null, 'Intro'),
  ];
  const solved = new Set(['locks']);
  const words = vocabulary(rooms, solved, new Set(['shop', 'duel']));
  const found = (line: string) => findRooms(rooms, readLine(line, words)).map((entry) => entry.slug);

  it('knows the words of the rooms it was given, categories in the order of the catalogue', () => {
    expect(words.filter((word) => word.group === 'category').map((word) => word.slug)).toEqual(['web', 'ai', 'pwn']);
    expect(words.filter((word) => word.group === 'topic').map((word) => word.slug))
      .toEqual(['prompt-injection', 'sql-injection', 'stack-overflow', 'xss']);
    expect(vocabulary(rooms, null, new Set()).some((word) => word.slug === 'solved')).toBe(false);
  });

  it('keeps one meaning for a word, also when a topic has the name of a category', () => {
    const list = vocabulary([room('a', 'Web', 'Web', 'Easy'), room('b', 'Hardware', 'web', 'Easy')], null, new Set());
    expect(list.filter((word) => word.slug === 'web')).toHaveLength(1);
    expect(list.find((word) => word.slug === 'hardware')?.group).toBe('category');
  });

  it('shows every room for an empty line, from the first level up', () => {
    expect(found('')).toEqual(['badge', 'shop', 'locks', 'duel', 'old-notes']);
  });

  it('takes any of the words of one kind, and all of the kinds together', () => {
    expect(found('easy medium ')).toEqual(['shop', 'locks', 'duel']);
    expect(found('web easy medium ')).toEqual(['shop', 'duel']);
    expect(found('SQL-injection ')).toEqual(['shop']);
    expect(found('kali ')).toEqual(['old-notes']);
    expect(found('ai-model ')).toEqual(['locks']);
    expect(found('duel ')).toEqual(['duel']);
    expect(found('web kali ')).toEqual([]);
  });

  it('leaves out the words with a minus', () => {
    expect(found('-web ')).toEqual(['locks', 'old-notes']);
    expect(found('easy -solved ')).toEqual(['shop']);
  });

  it('finds the rooms with a star, together with the other kinds of words', () => {
    expect(found('starred ')).toEqual(['shop', 'duel']);
    expect(found('starred easy ')).toEqual(['shop']);
    expect(found('starred solved ')).toEqual([]);
    expect(found('web -starred ')).toEqual(['badge']);
  });

  it('looks for the other words in titles and topics', () => {
    expect(found('night')).toEqual(['shop']);
    expect(found('injection ')).toEqual(['shop', 'locks']);
    expect(found('overflow')).toEqual(['old-notes']);
    expect(found('osint ')).toEqual([]);
    expect(findRooms([room('vault', 'Crypto', null, 'Easy')], readLine('cryptography ', words))).toHaveLength(1);
    expect(found('old no')).toEqual(['old-notes']);
  });

  it('does not filter by a word that is only half typed', () => {
    expect(found('easy sq')).toEqual(['shop', 'locks']);
    expect(completions(readLine('easy sq', words), words).map((word) => word.slug)).toEqual(['sql-injection']);
    expect(completions(readLine('easy ', words), words)).toEqual([]);
    expect(completions(readLine('hard', words), words)).toEqual([]);
    expect(complete('easy -sq', 'sql-injection')).toBe('easy -sql-injection ');
  });

  it('counts what a word would give next to the other kinds', () => {
    const count = (line: string, slug: string) => countWord(rooms, readLine(line, words), words.find((word) => word.slug === slug)!);
    expect(count('web easy ', 'medium')).toBe(1);
    expect(count('web easy ', 'easy')).toBe(1);
    expect(count('-solved ', 'solved')).toBe(1);
  });

  it('puts a word in the line and takes it out again, with or without its minus', () => {
    expect(putWord('', 'web')).toBe('web ');
    expect(putWord('web night', 'easy')).toBe('web night easy ');
    expect(putWord('web -solved easy ', 'solved')).toBe('web easy ');
    expect(putWord('web ', 'web')).toBe('');
  });
});

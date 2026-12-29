import { Room } from '../../core/api/room.model';

// The categories in the order of the catalogue. The names on the left are what the API sends.
const CATEGORIES: Record<string, string> = {
  Web: 'Web',
  Ai: 'AI',
  Network: 'Network',
  Pivoting: 'Pivoting',
  Defense: 'Defense',
  Forensics: 'Forensics',
  Crypto: 'Cryptography',
  Reverse: 'Reverse engineering',
  Pwn: 'Pwn',
  Osint: 'OSINT',
};
export const LEVELS = ['Intro', 'Easy', 'Medium', 'Hard', 'RedTeam'];

// The API sends the stored name; a few read better with a space.
const LEVEL_NAMES: Record<string, string> = { RedTeam: 'Red Team' };
export const levelName = (level: string) => LEVEL_NAMES[level] ?? level;

export const categoryName = (category: string) => CATEGORIES[category] ?? category;

// ---- the words ----

export type WordGroup = 'category' | 'topic' | 'level' | 'needs' | 'kind' | 'progress' | 'mark' | 'update';

// One word of the filter: how it is written, which question it answers and which rooms it means.
export interface Word {
  slug: string;
  group: WordGroup;
  has: (room: Room) => boolean;
}

// "SQL injection" is written sql-injection.
export const toSlug = (name: string) => name.toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, '');

// What the teacher has from the store. Only the store knows it, and rooms have no stars there.
export interface StoreMarks {
  installed: ReadonlySet<string>;
  // Installed, with a newer version in the store.
  updates: ReadonlySet<string>;
}

// Every word these rooms can be filtered by. "solved" is null where that is not known.
export function vocabulary(
  rooms: Room[], solved: ReadonlySet<string> | null, starred: ReadonlySet<string>, store: StoreMarks | null = null,
): Word[] {
  const words = new Map<string, Word>();
  // The first meaning of a word wins, so a teacher's topic cannot take over the word of a category.
  const add = (slug: string, group: WordGroup, has: Word['has']) => {
    if (slug && !words.has(slug)) {
      words.set(slug, { slug, group, has });
    }
  };

  const used = new Set(rooms.map((room) => room.category));
  const known = Object.keys(CATEGORIES).filter((category) => used.has(category));
  for (const category of new Set([...known, ...used])) {
    add(toSlug(category), 'category', (room) => room.category === category);
  }
  for (const level of LEVELS) {
    add(toSlug(levelName(level)), 'level', (room) => room.difficulty === level);
  }
  add('browser', 'needs', (room) => !room.needsKali);
  add('kali', 'needs', (room) => !!room.needsKali);
  add('ai-model', 'kind', (room) => !!room.usesAi);
  add('duel', 'kind', (room) => (room.players ?? 1) > 1);
  if (store) {
    add('installed', 'mark', (room) => store.installed.has(room.slug));
    add('update-available', 'update', (room) => store.updates.has(room.slug));
  } else {
    add('starred', 'mark', (room) => starred.has(room.slug));
  }
  if (solved) {
    add('solved', 'progress', (room) => solved.has(room.slug));
  }
  for (const slug of [...new Set(rooms.map((room) => toSlug(room.topic ?? '')))].sort()) {
    add(slug, 'topic', (room) => toSlug(room.topic ?? '') === slug);
  }
  return [...words.values()];
}

// ---- the line ----

export interface Line {
  // The line cut into words and the spaces between them, to draw it.
  parts: { text: string; word: Word | null; not: boolean }[];
  yes: Word[];
  no: Word[];
  // Words that mean nothing here are looked for in what the list shows: title, topic and category.
  text: string[];
  // The last word, while it is typed and can still become one of the known words.
  half: string;
}

export function readLine(line: string, words: Word[]): Line {
  const result: Line = { parts: [], yes: [], no: [], text: [], half: '' };
  const pieces = line.split(/(\s+)/).filter(Boolean);
  pieces.forEach((piece, i) => {
    const not = piece.startsWith('-');
    const slug = piece.slice(not ? 1 : 0).toLowerCase();
    const word = words.find((entry) => entry.slug === slug) ?? null;
    result.parts.push({ text: piece, word, not });
    if (word) {
      (not ? result.no : result.yes).push(word);
    } else if (slug.trim()) {
      if (i === pieces.length - 1 && words.some((entry) => entry.slug.startsWith(slug))) {
        result.half = slug;
      } else {
        result.text.push(slug);
      }
    }
  });
  return result;
}

export const completions = (line: Line, words: Word[]) =>
  line.half ? words.filter((word) => word.slug.startsWith(line.half)) : [];

// The line with its last, half typed word finished.
export const complete = (line: string, slug: string) => `${line.replace(/[^\s-][^\s]*$/, '')}${slug} `;

// Puts a word at the end of the line, or takes it out. The other words stay as they were typed.
export function putWord(line: string, slug: string): string {
  const pieces = line.split(/\s+/).filter(Boolean);
  const others = pieces.filter((piece) => piece.replace(/^-/, '').toLowerCase() !== slug);
  const next = others.length < pieces.length ? others : [...pieces, slug];
  return next.length ? `${next.join(' ')} ` : '';
}

// ---- the rooms ----

// Any of the words of one group, all of the groups together, and none of the words with a minus.
function fits(room: Room, line: Line): boolean {
  const title = `${room.title} ${room.topic ?? ''} ${categoryName(room.category)}`.toLowerCase();
  return line.text.every((text) => title.includes(text))
    && !line.no.some((word) => word.has(room))
    && line.yes.every((word) => word.has(room) || line.yes.some((other) => other.group === word.group && other.has(room)));
}

export function findRooms(rooms: Room[], line: Line): Room[] {
  const level = (room: Room) => LEVELS.indexOf(room.difficulty);
  return rooms.filter((room) => fits(room, line))
    .sort((a, b) => level(a) - level(b) || a.points - b.points || categoryOrder(a) - categoryOrder(b) || a.title.localeCompare(b.title));
}

// A new star or solve makes the list again; when the same rooms come out, the page stays where it was scrolled.
export const sameRooms = (a: Room[], b: Room[]) => a.length === b.length && a.every((room, i) => room === b[i]);

const categoryOrder = (room: Room) => {
  const index = Object.keys(CATEGORIES).indexOf(room.category);
  return index < 0 ? 99 : index;
};

// How many rooms a word gives next to the choices of the other groups; for a word with a minus, how many it leaves out.
export function countWord(rooms: Room[], line: Line, word: Word): number {
  const others = {
    ...line,
    yes: line.yes.filter((other) => other.group !== word.group),
    no: line.no.filter((other) => other !== word),
  };
  return rooms.filter((room) => word.has(room) && fits(room, others)).length;
}

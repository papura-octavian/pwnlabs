import { Component, computed, inject, input, model, signal } from '@angular/core';
import { Room } from '../../core/api/room.model';
import { RoomStars } from '../../core/room-stars';
import { StoreMarks, Word, WordGroup, complete, completions, countWord, findRooms, putWord, readLine, vocabulary } from './room-catalog';

// The most used topics; the others are found by typing.
const TOPICS_SHOWN = 5;
// On a narrow screen, under the line.
const SUGGESTED = 4;

const ROWS: { name: string; groups: WordGroup[] }[] = [
  { name: 'Category', groups: ['category'] },
  { name: 'Topic', groups: ['topic'] },
  { name: 'Level', groups: ['level'] },
  { name: 'Also', groups: ['needs', 'kind', 'mark', 'update', 'progress'] },
];

// A list of rooms is filtered by a line of words, for example "web easy -solved".
// The words under the line only help to write it. What is placed inside the element stands left of the count,
// and what has the attribute "end" stands right of it.
@Component({
  selector: 'app-room-filter',
  styleUrl: './room-filter.scss',
  templateUrl: './room-filter.html',
})
export class RoomFilter {
  readonly rooms = input.required<Room[]>();
  // The rooms the user solved; null where that is not known, and then there is no word for it.
  readonly solved = input<ReadonlySet<string> | null>(null);
  // Only in the store: the rooms the teacher has already, and those with a newer version.
  readonly store = input<StoreMarks | null>(null);
  readonly line = model.required<string>();

  private readonly stars = inject(RoomStars);
  private readonly words = computed(() => vocabulary(this.rooms(), this.solved(), this.stars.slugs(), this.store()));
  protected readonly example = computed(() => (this.solved() ? 'solved' : 'duel'));
  protected readonly read = computed(() => readLine(this.line(), this.words()));
  protected readonly count = computed(() => findRooms(this.rooms(), this.read()).length);

  private readonly counts = computed(() => new Map(this.words().map((word) => [word, countWord(this.rooms(), this.read(), word)])));

  // What the half typed word can become, the one with the most rooms first.
  private readonly completions = computed(() =>
    completions(this.read(), this.words()).sort((a, b) => this.counts().get(b)! - this.counts().get(a)!),
  );
  protected readonly ghost = computed(() => this.completions()[0]?.slug.slice(this.read().half.length) ?? '');

  protected readonly wordsOpen = signal(false);
  protected readonly suggested = computed(() => (this.read().half ? this.completions().slice(0, SUGGESTED).map((word) => word.slug) : []));

  protected readonly rows = computed(() =>
    ROWS.map(({ name, groups }) => {
      const words = this.words().filter((word) => groups.includes(word.group)).map((word) => this.describe(word));
      if (name !== 'Topic') {
        return { name, words, more: 0 };
      }
      const topics = words.filter((word) => word.count || word.state || word.fitsHalf)
        .sort((a, b) => Number(!!b.state) - Number(!!a.state) || Number(b.fitsHalf) - Number(a.fitsHalf) || b.count - a.count);
      const shown = Math.max(TOPICS_SHOWN, topics.filter((word) => word.state).length);
      return { name, words: topics.slice(0, shown), more: Math.max(0, topics.length - shown) };
    }).filter((row) => row.words.length),
  );

  private describe(word: Word) {
    const { yes, no } = this.read();
    const state = yes.includes(word) ? 'yes' : no.includes(word) ? 'no' : null;
    const count = this.counts().get(word)!;
    const fitsHalf = this.completions().includes(word);
    return { slug: word.slug, state, count, fitsHalf, faint: !state && (this.completions().length ? !fitsHalf : !count) };
  }

  // A click finishes the word that is being typed, when it is that one, and replaces it otherwise.
  protected put(slug: string): void {
    const line = this.line();
    if (this.completions().some((word) => word.slug === slug)) {
      this.line.set(complete(line, slug));
    } else {
      this.line.set(putWord(this.read().half ? line.replace(/\S+$/, '') : line, slug));
    }
  }

  protected finish(event: Event): void {
    const [first] = this.completions();
    if (first) {
      event.preventDefault();
      this.line.set(complete(this.line(), first.slug));
    } else if ((event as KeyboardEvent).key === 'Enter') {
      // The filter can stand in a form, which must not be sent from here.
      event.preventDefault();
    }
  }
}

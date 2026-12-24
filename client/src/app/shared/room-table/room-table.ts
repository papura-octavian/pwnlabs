import { Component, ElementRef, computed, effect, input, linkedSignal, output, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Room } from '../../core/api/room.model';
import { Star } from '../star/star';
import { categoryName, toSlug } from '../room-filter/room-catalog';
import { megabytes, memoryOf } from '../room-memory';

// How many rows are added when the end of the list comes near.
const STEP = 60;

// Memory for one student. A room nobody measured shows its limit.
function describe(room: Room): { text: string; title: string } | null {
  const memory = memoryOf(room);
  return memory && {
    text: (room.resources!.memoryMb === null ? 'up to ' : '') + megabytes(memory.usual),
    title: `For each student: ${megabytes(memory.most)} at most`,
  };
}

// A list of rooms, long or short: only the rows somebody scrolled to are in the page.
@Component({
  imports: [RouterLink, Star],
  selector: 'app-room-table',
  styleUrl: './room-table.scss',
  templateUrl: './room-table.html',
})
export class RoomTable {
  readonly rooms = input.required<Room[]>();
  readonly solved = input<ReadonlySet<string>>(new Set());
  // The slugs of the chosen rooms, where rooms are chosen; without it a title opens its room.
  readonly chosen = input<string[] | null>(null);
  readonly toggled = output<string>();
  // A value was clicked; this is its word in the filter.
  readonly picked = output<string>();

  // Another list starts again from the top.
  private readonly limit = linkedSignal({ source: this.rooms, computation: () => STEP });
  protected readonly hasMore = computed(() => this.rooms().length > this.limit());
  protected readonly rows = computed(() =>
    this.rooms().slice(0, this.limit()).map((room) => ({
      room,
      // A category is written in the filter the way the API names it, not the way it is shown.
      category: { name: categoryName(room.category), word: toSlug(room.category) },
      memory: describe(room),
      values: [
        room.topic ?? '',
        room.difficulty,
        room.needsKali ? 'Kali' : 'Browser',
        room.usesAi ? 'AI model' : '',
        (room.players ?? 1) > 1 ? 'Duel' : '',
      ].map((name) => ({ name, word: toSlug(name) })),
    })),
  );

  private readonly end = viewChild<ElementRef<HTMLElement>>('end');

  constructor() {
    effect((onCleanup) => {
      const end = this.end()?.nativeElement;
      // Watching again after every step also covers a screen that is taller than one step.
      this.limit();
      if (!end) {
        return;
      }
      const observer = new IntersectionObserver(
        (entries) => entries.some((entry) => entry.isIntersecting) && this.limit.update((limit) => limit + STEP),
        { rootMargin: '600px' },
      );
      observer.observe(end);
      onCleanup(() => observer.disconnect());
    });
  }
}

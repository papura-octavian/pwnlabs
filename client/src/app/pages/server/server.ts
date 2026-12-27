import { Component, computed, inject, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { ServerApi } from '../../core/api/server-api';
import { ServerDetails } from '../../core/api/server.model';
import { count } from '../../shared/cells';
import { gigabytes, megabytes } from '../../shared/room-memory';
import { AiModels } from './ai-models/ai-models';
import { Choice, limitsOf } from './limits';
import { Teachers } from './teachers/teachers';

// More blocks than this would only be a wall.
const MOST_SEATS = 120;
// The server refuses more.
const MOST_LABS_EACH = 10;

// What this server can carry. Every teacher can look; only the owner changes it.
@Component({
  imports: [AiModels, Teachers],
  selector: 'app-server',
  styleUrl: './server.scss',
  templateUrl: './server.html',
})
export class Server {
  private readonly api = inject(ServerApi);

  protected readonly server = signal<ServerDetails | null>(null);
  protected readonly failed = signal(false);
  protected readonly choice = signal<Choice>({ memoryGb: 1, labs: null, desktops: null, each: 1 });
  protected readonly dirty = signal(false);
  protected readonly saving = signal(false);
  protected readonly saved = signal(false);
  protected readonly error = signal('');
  protected readonly gigabytes = gigabytes;
  protected readonly megabytes = megabytes;

  protected readonly found = computed(() => {
    const { totalMemoryMb, processors, card } = this.server()!;
    const parts = [`${gigabytes(totalMemoryMb)} of memory (RAM)`, count(processors, 'processor core')];
    return card
      ? `${parts.join(', ')} and ${/^[aeiou]|^NV/i.test(card.name) ? 'an' : 'a'} ${card.name} with ${gigabytes(card.memoryMb)}`
      : parts.join(' and ');
  });
  protected readonly dockerHasLess = computed(() => this.server()!.computerMemoryMb > this.server()!.totalMemoryMb * 1.1);
  protected readonly diskIsLow = computed(() => {
    const { freeDiskMb, minFreeDiskMb } = this.server()!;
    return freeDiskMb !== null && freeDiskMb < minFreeDiskMb;
  });

  protected readonly share = (mb: number) => `${Math.min(100, (100 * mb) / this.server()!.totalMemoryMb)}%`;
  protected readonly now = computed(() => {
    const { labs, desktops, memoryMb } = this.server()!.use;
    if (!labs && !desktops) {
      return 'No labs are running now';
    }
    const parts = [labs ? count(labs, 'lab') : '', desktops ? `${desktops} Kali` : ''].filter(Boolean);
    return `Running now: ${parts.join(' and ')}, about ${megabytes(memoryMb)}`;
  });

  protected readonly limits = computed(() => limitsOf(this.server()!, this.choice()));
  protected readonly manual = computed(() => this.choice().labs !== null || this.choice().desktops !== null);
  protected readonly hasKali = computed(() => this.server()!.mostDesktops > 0);
  protected readonly labSeats = computed(() => seats(this.limits().students, this.limits().labsFit));
  protected readonly kaliSeats = computed(() => seats(this.limits().desktops, this.limits().desktopsFit));
  protected readonly most = MOST_LABS_EACH;
  protected readonly eachText = computed(() => {
    const { each } = this.choice();
    return each === 1 ? 'A student stops one lab before starting the next. This takes the least memory.'
      : `A student can leave ${each} labs running and go between them.${this.hasKali() ? ' Kali stays one for each student.' : ''}`;
  });
  // What the numbers of students are counted with.
  protected readonly counted = computed(() => {
    const server = this.server()!;
    const { worstMb } = this.limits();
    const rooms = server.heaviestRooms.slice(0, this.choice().each)
      .map((room) => `${room.title ?? 'a room of another teacher'} ${megabytes(room.memoryMb)}`);
    if (!rooms.length) {
      return `Counted with ${megabytes(worstMb)} for each student.`;
    }
    return rooms.length === 1 ? `Worst case: every student keeps the heaviest room open, ${rooms[0]}.`
      : `Worst case: every student keeps the ${rooms.length} heaviest rooms open at once: ${rooms.slice(0, -1).join(', ')} and ${rooms.at(-1)}. Together ${megabytes(worstMb)} for each student.`;
  });
  protected readonly limitText = computed(() => {
    const { labs, desktops } = this.limits();
    const most = `pwnlabs starts at most ${count(labs, 'lab')}${this.hasKali() ? ` and ${desktops} Kali` : ''} at the same time`;
    return this.manual() ? `${most}, as ${this.server()!.isOwner ? 'you' : 'the owner'} set.` : `${most}. It chose from the memory.`;
  });

  constructor() {
    this.load();
  }

  protected load(): void {
    this.api.getDetails().subscribe({
      next: (server) => {
        this.server.set(server);
        if (!this.dirty()) {
          this.choice.set({
            memoryGb: Math.max(1, Math.round(server.memoryMb / 1024)), labs: server.labLimit,
            desktops: server.mostDesktops === 0 ? null : server.desktopLimit, each: server.labsEach,
          });
        }
      },
      error: () => this.failed.set(true),
    });
  }

  protected change(part: Partial<Choice>): void {
    this.choice.update((choice) => ({ ...choice, ...part }));
    this.dirty.set(true);
    this.saved.set(false);
    this.error.set('');
  }

  // The bar starts at 0, so its handle stands where the grey part ends. The labs always get at least 1 GB.
  protected moveMemory(bar: HTMLInputElement): void {
    const memoryGb = Math.max(1, Math.floor(Number(bar.value)));
    bar.value = String(memoryGb);
    this.change({ memoryGb });
  }

  protected flipManual(): void {
    const { labs, desktops } = this.limits();
    this.change(this.manual() ? { labs: null, desktops: null } : { labs, desktops: this.hasKali() ? desktops : null });
  }

  // An empty field while typing is the smallest number, not "pwnlabs chooses".
  protected number(text: string, least: number): number {
    return Math.max(least, Math.min(10_000, Math.floor(Number(text)) || 0));
  }

  protected save(): void {
    const { memoryGb, labs, desktops, each } = this.choice();
    this.saving.set(true);
    this.api.save({ memoryMb: memoryGb * 1024, labLimit: labs, desktopLimit: desktops, labsEach: each }).subscribe({
      next: () => {
        this.saving.set(false);
        this.dirty.set(false);
        this.saved.set(true);
        this.load();
      },
      error: (response: HttpErrorResponse) => {
        this.saving.set(false);
        this.error.set(response.error?.detail ?? 'Not saved. Try again.');
      },
    });
  }
}

function seats(all: number, fit: number): boolean[] {
  return Array.from({ length: Math.min(all, MOST_SEATS) }, (_, i) => i < fit);
}

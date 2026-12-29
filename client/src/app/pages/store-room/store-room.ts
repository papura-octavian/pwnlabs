import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { HttpErrorResponse } from '@angular/common/http';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { EMPTY, catchError } from 'rxjs';
import { RoomsApi } from '../../core/api/rooms-api';
import { StoreApi } from '../../core/api/store-api';
import { StoreMachine, StoreRoomDetail, storeImage } from '../../core/api/store.model';
import { count } from '../../shared/cells';
import { HiddenFlags } from '../../shared/hidden-flags/hidden-flags';
import { Level } from '../../shared/level/level';
import { fitOf } from '../../shared/class-fit';
import { categoryName } from '../../shared/room-filter/room-catalog';
import { gigabytes, megabytes, memoryOf } from '../../shared/room-memory';
import { Back } from '../../shared/back/back';

const REFRESH_MS = 2000;
const MOST_STUDENTS = 500;
// More blocks than this would only be a wall.
const MOST_SEATS = 120;

// The machines in the order they are reached: each column can be reached only from the one before it.
export function stepsOf(machines: StoreMachine[]): string[][] {
  const steps: string[][] = [];
  let before: (string | null)[] = [null];
  let left = machines;
  while (left.length) {
    const next = left.filter((machine) => before.includes(machine.behind ?? null));
    if (!next.length) {
      break;
    }
    steps.push(next.map((machine) => machine.name));
    left = left.filter((machine) => !next.includes(machine));
    before = next.map((machine) => machine.name);
  }
  return steps;
}

// A room of the store: what it is, what it takes, and whether the class fits.
@Component({
  imports: [Back, HiddenFlags, Level, RouterLink],
  selector: 'app-store-room',
  styleUrl: './store-room.scss',
  templateUrl: './store-room.html',
})
export class StoreRoomPage {
  private readonly api = inject(StoreApi);
  private readonly slug = inject(ActivatedRoute).snapshot.paramMap.get('slug')!;
  private timer?: ReturnType<typeof setTimeout>;

  protected readonly room = signal<StoreRoomDetail | null>(null);
  protected readonly notFound = signal(false);
  protected readonly busy = signal(false);
  protected readonly error = signal('');
  private readonly server = toSignal(inject(RoomsApi).getServer().pipe(catchError(() => EMPTY)), { initialValue: null });

  protected readonly image = computed(() => (this.room()!.hasImage ? storeImage(this.room()!) : null));
  protected readonly info = computed(() => {
    const room = this.room()!;
    return [categoryName(room.category), room.topic, count(room.points, 'point')].filter(Boolean).join(', ');
  });
  protected readonly paragraphs = computed(() => this.room()!.description.split(/\n\s*\n/).map((text) => text.trim()).filter(Boolean));
  protected readonly flagsTitle = computed(() => `${count(this.room()!.flags.length, 'flag')} to find`);
  protected readonly steps = computed(() => stepsOf(this.room()!.machines));

  protected readonly takes = computed(() => {
    const room = this.room()!;
    const memory = memoryOf(room)!;
    const machines = room.machines.length + 1;
    const measured = room.resources!.memoryMb !== null;
    const cores = room.resources!.maxCpu;
    const duel = (room.players ?? 1) > 1;
    return [
      { name: 'Memory (RAM)', value: `${measured ? '' : 'up to '}${megabytes(memory.usual)} for each student`, more: `never more than ${megabytes(memory.most)}` },
      { name: 'Processor', value: cores === 0.5 ? 'Half a core' : count(cores, 'core'), more: `at most, for each ${duel ? 'pair' : 'student'}` },
      room.isMachine
        ? { name: 'Where students work', value: 'In the Kali of pwnlabs', more: 'their own Kali sees only the website of the machine' }
        : room.needsKali
        ? { name: 'Where students work', value: 'Best in Kali', more: 'yours in the browser, or their own' }
        : { name: 'Where students work', value: 'In the browser', more: 'nothing to install for them' },
      { name: 'Machines', value: `${machines} in each lab`, more: duel ? 'two students share them' : machines > 1 ? 'every student gets all of them' : 'every student gets their own' },
      ...(room.needsRoot
        ? [{ name: 'Rights', value: 'Root inside the lab', more: 'less closed than other labs, but still without internet and apart from other students' }]
        : []),
      ...(room.ai ? [{ name: 'AI model', value: room.ai.model, more: 'one for the whole class, it answers one student at a time' }] : []),
      room.usesAi
        ? { name: 'Install by hand', value: 'Ollama', more: 'the program that runs the AI model' }
        : { name: 'Install by hand', value: 'Nothing', more: 'pwnlabs brings everything' },
    ];
  });

  // The model has to be downloaded with the room.
  protected readonly bringsModel = computed(() => {
    const ai = this.room()!.ai;
    return !!ai?.hasOllama && !ai.isHere && !ai.isElsewhere;
  });
  protected readonly action = computed(() => {
    const { state, ai } = this.room()!;
    if (state !== 'Available') {
      return state === 'Update' ? 'Update' : 'Try again';
    }
    return !this.bringsModel() ? 'Install' : `Install with its model${ai!.sizeMb ? `, ${gigabytes(ai!.sizeMb)}` : ''}`;
  });

  // The class.
  protected readonly students = signal(30);
  protected readonly kali = signal(false);
  protected readonly fit = computed(() => {
    const server = this.server();
    const students = this.students();
    if (!server || !students) {
      return null;
    }
    const { fits, needMb, labs, advice } = fitOf([this.room()!], students, this.kali(), server);
    const all = fits >= students;
    return {
      all, advice,
      seats: Array.from({ length: Math.min(students, MOST_SEATS) }, (_, i) => i < fits),
      verdict: all ? (students === 1 ? 'One student fits' : `All ${students} students fit`) : `${fits} of ${students} students fit`,
      numbers: [
        { name: 'Memory (RAM)', value: `${megabytes(needMb)} of ${megabytes(server.memoryMb)}`, bad: needMb > server.memoryMb },
        { name: 'Labs at the same time', value: `${labs} of ${server.labLimit}`, bad: labs > server.labLimit },
        ...(this.kali() ? [{ name: 'Kali at the same time', value: `${students} of ${server.desktopLimit}`, bad: students > server.desktopLimit }]
          : this.room()!.isMachine ? [{ name: 'Kali', value: 'needed for this room', bad: true }]
          : this.room()!.needsKali ? [{ name: 'Kali', value: 'on their own computers', bad: false }] : []),
      ],
    };
  });

  constructor() {
    this.load();
    inject(DestroyRef).onDestroy(() => clearTimeout(this.timer));
  }

  protected setStudents(text: string): void {
    this.students.set(Math.max(0, Math.min(MOST_STUDENTS, Math.floor(Number(text)) || 0)));
  }

  protected install(): void {
    this.busy.set(true);
    this.error.set('');
    this.api.install([this.slug]).subscribe({
      next: (problem) => {
        this.error.set(problem ?? '');
        this.load();
      },
      error: (response: HttpErrorResponse) => {
        this.busy.set(false);
        this.error.set(response.error?.detail ?? 'The room could not be installed. Try again.');
      },
    });
  }

  protected load(): void {
    this.api.getRoom(this.slug).subscribe({
      next: (room) => {
        this.busy.set(false);
        this.room.set(room);
        clearTimeout(this.timer);
        if (room.state === 'Installing') {
          this.timer = setTimeout(() => this.load(), REFRESH_MS);
        }
      },
      error: () => {
        this.busy.set(false);
        this.notFound.set(!this.room());
      },
    });
  }
}

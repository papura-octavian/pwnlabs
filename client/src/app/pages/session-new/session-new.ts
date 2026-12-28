import { Component, computed, inject, signal } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { AbstractControl, NonNullableFormBuilder, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { HttpErrorResponse } from '@angular/common/http';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { EMPTY, catchError, debounceTime, map, of, startWith, switchMap, tap } from 'rxjs';
import { GroupsApi } from '../../core/api/groups-api';
import { RoomsApi } from '../../core/api/rooms-api';
import { SessionsApi } from '../../core/api/sessions-api';
import { RoomStars } from '../../core/room-stars';
import { findRooms, putWord, readLine, sameRooms, vocabulary } from '../../shared/room-filter/room-catalog';
import { RoomFilter } from '../../shared/room-filter/room-filter';
import { RoomTable } from '../../shared/room-table/room-table';
import { count } from '../../shared/cells';
import { aiProblem } from '../../shared/ai-problem';
import { AiWarning } from '../../shared/ai-warning/ai-warning';
import { fitOf } from '../../shared/class-fit';
import { megabytes } from '../../shared/room-memory';
import { Seats } from '../../shared/seats/seats';
import { Icon } from '../../shared/icon/icon';
import { Back } from '../../shared/back/back';

const MIN_MINUTES = 5;
// Several rooms pressed one after another are one question to the server.
const AI_CHECK_MS = 200;

@Component({
  imports: [Back, AiWarning, RoomFilter, RoomTable, Icon, ReactiveFormsModule, RouterLink, Seats],
  selector: 'app-session-new',
  styleUrl: './session-new.scss',
  templateUrl: './session-new.html',
})
export class SessionNew {
  private readonly sessionsApi = inject(SessionsApi);
  private readonly stars = inject(RoomStars);
  private readonly router = inject(Router);

  protected readonly form = inject(NonNullableFormBuilder).group({
    name: ['', [Validators.required, Validators.maxLength(80)]],
    groupId: ['', Validators.required],
    hours: [0, Validators.min(0)],
    minutes: [50, Validators.min(0)],
    isExam: [false],
    hasDesktop: [false],
  }, { validators: longEnough });

  // With a single group there is nothing to choose.
  protected readonly groups = toSignal(
    inject(GroupsApi).getAll().pipe(tap((list) => list.length === 1 && this.form.patchValue({ groupId: list[0].id }))),
  );
  private readonly roomsApi = inject(RoomsApi);
  protected readonly rooms = toSignal(this.roomsApi.getAll(), { initialValue: [] });
  private readonly server = toSignal(this.roomsApi.getServer().pipe(catchError(() => EMPTY)), { initialValue: null });
  protected readonly line = signal('');
  protected readonly found = computed(
    () => findRooms(this.rooms(), readLine(this.line(), vocabulary(this.rooms(), null, this.stars.slugs()))),
    { equal: sameRooms },
  );
  // In the order they were chosen, also when the filter hides them.
  protected readonly chosenRooms = computed(() => this.chosen().flatMap((slug) => this.rooms().find((room) => room.slug === slug) ?? []));

  // Slugs in the order they were chosen, which is the order students see. "Use it in a new session", on the page
  // of a room, brings the first one in the address.
  protected readonly chosen = signal<string[]>(inject(ActivatedRoute).snapshot.queryParamMap.getAll('room'));
  protected readonly points = computed(() => this.chosenRooms().reduce((sum, room) => sum + room.points, 0));
  protected readonly kaliRooms = computed(() => {
    const rooms = this.chosenRooms().filter((room) => room.needsKali).length;
    return rooms ? count(rooms, 'room is best done in Kali', 'rooms are best done in Kali') : '';
  });
  protected readonly machines = computed(() => {
    const rooms = this.chosenRooms().filter((room) => room.isMachine).length;
    return rooms ? count(rooms, 'room cannot be solved', 'rooms cannot be solved') : '';
  });
  // Does the class fit when everyone keeps the rooms open that need the most, as many as a student may?
  private readonly answers = toSignal(this.form.valueChanges.pipe(startWith(null), map(() => this.form.getRawValue())), { requireSync: true });
  protected readonly fit = computed(() => {
    const { groupId, hasDesktop } = this.answers();
    const students = this.groups()?.find((group) => group.id === groupId)?.studentCount ?? 0;
    const server = this.server();
    const rooms = this.chosenRooms().filter((room) => room.resources);
    if (!students || !server || !rooms.length) {
      return null;
    }
    const { fits, needMb, advice, fitsWithoutKali } = fitOf(rooms, students, hasDesktop, server);
    const all = fits >= students;
    const open = Math.min(server.labsEach, rooms.length);
    return {
      students, fits, all, fitsWithoutKali,
      title: all ? (students === 1 ? 'The student fits' : `All ${students} students fit`) : `${fits} of ${count(students, 'student')} ${fits === 1 ? 'fits' : 'fit'}`,
      text: all ? `${open > 1 ? `With ${open} labs open each, they` : 'They'} need about ${megabytes(needMb)} of the ${megabytes(server.memoryMb)} the labs of your server may use.` : advice,
    };
  });
  // The AI models of the chosen rooms: do they fit on the graphics card together?
  private readonly aiRooms = computed(() => this.chosenRooms().filter((room) => room.usesAi).map((room) => room.slug), { equal: sameList });
  // How many times the teacher asked to look again.
  private readonly aiPresses = signal(0);
  protected readonly checkingAi = signal(false);
  private readonly ai = toSignal(
    toObservable(computed(() => ({ slugs: this.aiRooms(), press: this.aiPresses() }))).pipe(
      debounceTime(AI_CHECK_MS),
      switchMap(({ slugs }) => (slugs.length ? this.sessionsApi.checkAi(slugs).pipe(catchError(() => of(null))) : of(null))),
      tap(() => this.checkingAi.set(false)),
    ), { initialValue: null });
  protected readonly aiProblem = computed(() => aiProblem(this.ai()));
  // What the teacher should know when nothing is wrong.
  protected readonly aiText = computed(() => {
    const own = this.ai()?.key?.rooms.length ?? 0;
    const shared = this.aiRooms().length - own;
    return [
      shared > 0 ? `${count(shared, 'room talks', 'rooms talk')} to an AI model. All students share it, so answers get slower when many ask at once.` : '',
      own ? `${count(own, 'room answers', 'rooms answer')} through your API key. You can choose how many answers each student gets on the page of the session.` : '',
    ].filter(Boolean).join(' ');
  });
  protected readonly count = count;
  // The rooms the filter found that a session may have.
  private readonly usable = computed(() => this.found().filter((room) => room.verification !== 'NotTested').map((room) => room.slug));
  protected readonly notChosen = computed(() => this.usable().filter((slug) => !this.chosen().includes(slug)));
  protected readonly submitting = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  // Tried to send the form without rooms.
  protected readonly noRooms = signal(false);

  protected toggle(slug: string): void {
    this.chosen.update((list) => (list.includes(slug) ? list.filter((s) => s !== slug) : [...list, slug]));
  }

  protected chooseFound(): void {
    this.chosen.update((list) => [...list, ...this.notChosen()]);
  }

  protected pick(word: string): void {
    this.line.update((line) => putWord(line, word));
  }

  protected checkAiAgain(): void {
    this.checkingAi.set(true);
    this.aiPresses.update((presses) => presses + 1);
  }

  protected turnKaliOff(): void {
    this.form.patchValue({ hasDesktop: false });
  }

  protected submit(): void {
    this.form.markAllAsTouched();
    this.noRooms.set(!this.chosenRooms().length);
    if (this.form.invalid || this.noRooms()) {
      return;
    }

    this.submitting.set(true);
    this.errorMessage.set(null);
    const { hours, minutes, ...rest } = this.form.getRawValue();
    this.sessionsApi.create({ ...rest, durationMinutes: toMinutes(hours, minutes), rooms: this.chosenRooms().map((room) => room.slug) }).subscribe({
      next: (session) => this.router.navigate(['/sessions', session.id]),
      error: (err: HttpErrorResponse) => {
        this.submitting.set(false);
        this.errorMessage.set(err.error?.detail ?? firstError(err) ?? 'Could not create the session. Please try again.');
      },
    });
  }
}

function sameList(a: string[], b: string[]): boolean {
  return a.length === b.length && a.every((slug, i) => slug === b[i]);
}

// An emptied number field holds null.
function toMinutes(hours: number | null, minutes: number | null): number {
  return Math.round((hours ?? 0) * 60 + (minutes ?? 0));
}

function longEnough(form: AbstractControl): ValidationErrors | null {
  const { hours, minutes } = form.value;
  return toMinutes(hours, minutes) >= MIN_MINUTES ? null : { tooShort: true };
}

// What the server says about a field it did not accept.
function firstError(err: HttpErrorResponse): string | undefined {
  return (Object.values(err.error?.errors ?? {}) as string[][]).flat()[0];
}

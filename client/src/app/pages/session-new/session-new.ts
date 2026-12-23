import { Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { AbstractControl, NonNullableFormBuilder, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { HttpErrorResponse } from '@angular/common/http';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { tap } from 'rxjs';
import { GroupsApi } from '../../core/api/groups-api';
import { RoomsApi } from '../../core/api/rooms-api';
import { SessionsApi } from '../../core/api/sessions-api';
import { RoomStars } from '../../core/room-stars';
import { findRooms, putWord, readLine, sameRooms, vocabulary } from '../../shared/room-filter/room-catalog';
import { RoomFilter } from '../../shared/room-filter/room-filter';
import { RoomTable } from '../../shared/room-table/room-table';
import { count } from '../../shared/cells';
import { Icon } from '../../shared/icon/icon';

const MIN_MINUTES = 5;

@Component({
  imports: [RoomFilter, RoomTable, Icon, ReactiveFormsModule, RouterLink],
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
  protected readonly rooms = toSignal(inject(RoomsApi).getAll(), { initialValue: [] });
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
    return rooms ? count(rooms, 'room needs Kali', 'rooms need Kali') : '';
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

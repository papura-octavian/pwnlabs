import { Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { HttpErrorResponse } from '@angular/common/http';
import { Router, RouterLink } from '@angular/router';
import { tap } from 'rxjs';
import { GroupsApi } from '../../core/api/groups-api';
import { RoomsApi } from '../../core/api/rooms-api';
import { SessionsApi } from '../../core/api/sessions-api';
import { Icon } from '../../shared/icon/icon';

@Component({
  imports: [ReactiveFormsModule, RouterLink, Icon],
  selector: 'app-session-new',
  styleUrl: './session-new.scss',
  templateUrl: './session-new.html',
})
export class SessionNew {
  private readonly sessionsApi = inject(SessionsApi);
  private readonly router = inject(Router);

  protected readonly form = inject(NonNullableFormBuilder).group({
    name: ['', [Validators.required, Validators.maxLength(80)]],
    groupId: ['', Validators.required],
    durationMinutes: [50, [Validators.required, Validators.min(5), Validators.max(480)]],
    isExam: [false],
    hasDesktop: [false],
  });

  // With a single group there is nothing to choose.
  protected readonly groups = toSignal(
    inject(GroupsApi).getAll().pipe(tap((list) => list.length === 1 && this.form.patchValue({ groupId: list[0].id }))),
  );
  protected readonly rooms = toSignal(inject(RoomsApi).getAll(), { initialValue: [] });

  // Slugs in the order they were chosen, which is the order students see.
  protected readonly chosen = signal<string[]>([]);
  // Titles of the chosen rooms that need Kali.
  protected readonly kaliRooms = computed(() =>
    this.rooms().filter((room) => room.needsKali && this.chosen().includes(room.slug)).map((room) => room.title),
  );
  protected readonly submitting = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  protected toggle(slug: string): void {
    this.chosen.update((list) => (list.includes(slug) ? list.filter((s) => s !== slug) : [...list, slug]));
  }

  protected submit(): void {
    this.form.markAllAsTouched();
    if (this.form.invalid) {
      return;
    }
    if (!this.chosen().length) {
      this.errorMessage.set('Choose at least one room.');
      return;
    }

    this.submitting.set(true);
    this.errorMessage.set(null);
    this.sessionsApi.create({ ...this.form.getRawValue(), rooms: this.chosen() }).subscribe({
      next: (session) => this.router.navigate(['/sessions', session.id]),
      error: (err: HttpErrorResponse) => {
        this.submitting.set(false);
        this.errorMessage.set(err.error?.detail ?? 'Could not create the session. Please try again.');
      },
    });
  }
}

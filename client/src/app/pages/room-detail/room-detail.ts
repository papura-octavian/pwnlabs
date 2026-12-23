import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { RoomsApi } from '../../core/api/rooms-api';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { LabsApi } from '../../core/api/labs-api';
import { SessionsApi } from '../../core/api/sessions-api';
import { UsersApi } from '../../core/api/users-api';
import { LiveSessions } from '../../core/live/live-sessions';
import { AuthStore } from '../../core/auth/auth-store';
import { Lab, SubmitFlagResponse } from '../../core/api/lab.model';
import { Room, RoomProgress } from '../../core/api/room.model';
import { HttpErrorResponse } from '@angular/common/http';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { EMPTY, catchError } from 'rxjs';
import { LabPanel } from '../../shared/lab-panel/lab-panel';
import { Icon } from '../../shared/icon/icon';

const DUEL_POLL_MS = 3000;

@Component({
  imports: [RouterLink, LabPanel, Icon],
  selector: 'app-room-detail',
  styleUrl: './room-detail.scss',
  templateUrl: './room-detail.html',
})
export class RoomDetail {
  private readonly roomsApi = inject(RoomsApi);
  private readonly sessionsApi = inject(SessionsApi);
  private readonly params = inject(ActivatedRoute).snapshot.paramMap;
  private readonly slug = this.params.get('slug')!;
  // Set when a student opens the room from a session; null when a teacher tries the room.
  protected readonly sessionId = this.params.get('sessionId');
  protected readonly sessionName = signal('');
  // Labs can be started only while the session runs.
  protected readonly canStart = signal(true);
  // The session offers Kali in the browser.
  protected readonly hasDesktop = signal(false);
  private readonly labsApi = inject(LabsApi);
  private readonly usersApi = inject(UsersApi);
  protected readonly authStore = inject(AuthStore);

  private readonly myLabs = signal<Lab[]>([]);
  protected readonly room = signal<Room | null>(null);
  protected readonly notFound = signal(false);
  // The user's progress in this room; null when logged out or not loaded yet.
  protected readonly progress = signal<RoomProgress | null>(null);
  protected readonly starting = signal(false);
  // Looking for a classmate to play a duel with.
  protected readonly waiting = signal(false);
  protected readonly isDuel = computed(() => (this.room()?.players ?? 1) > 1 && this.sessionId !== null);
  private duelTimer?: ReturnType<typeof setTimeout>;
  protected readonly startError = signal<string | null>(null);
  protected readonly startedLab = signal<Lab | null>(null);
  protected readonly activeLab = computed(() =>
    this.startedLab() ?? this.myLabs().find((lab) => lab.roomSlug === this.slug && (lab.sessionId ?? null) === this.sessionId)
  );

  protected readonly flags = computed(() => this.room()?.flags ?? []);
  // Rooms with one flag keep the simple "Solved / Not solved yet" status and no flag list.
  protected readonly hasSeveralFlags = computed(() => this.flags().length > 1);
  protected readonly foundKeys = computed(() => new Set(this.progress()?.foundFlags ?? []));
  protected readonly foundCount = computed(() => this.flags().filter((f) => this.foundKeys().has(f.key)).length);
  protected readonly completed = computed(() => this.progress()?.completed ?? false);

  // The description may hold several paragraphs, separated by a blank line.
  protected readonly paragraphs = computed(() =>
    (this.room()?.description ?? '').split(/\n\s*\n/).map((p) => p.trim()).filter((p) => p.length > 0)
  );

  // Which starting account value was just copied ('username' or 'password').
  protected readonly copiedField = signal<string | null>(null);

  constructor() {
    inject(DestroyRef).onDestroy(() => this.stopLooking());
    const failed = () => this.notFound.set(true);

    if (this.sessionId) {
      // Again after every change in the session: the teacher may have given the labs more time.
      inject(LiveSessions)
        .watch(() => this.labsApi.getMine().pipe(catchError(() => EMPTY)), this.sessionId)
        .pipe(takeUntilDestroyed())
        .subscribe((labs) => this.showLabs(labs));
      this.sessionsApi.getMyRoom(this.sessionId, this.slug).subscribe({
        next: (response) => {
          this.room.set(response.room);
          this.progress.set(response.progress);
          this.sessionName.set(response.sessionName);
          this.canStart.set(response.status === 'Open');
          this.hasDesktop.set(response.hasDesktop);
        },
        error: failed,
      });
      return;
    }

    this.roomsApi.getBySlug(this.slug).subscribe({ next: (room) => this.room.set(room), error: failed });
    if (this.authStore.isLoggedIn()) {
      this.loadMyLabs();
      this.usersApi.getMyRoomProgress(this.slug).subscribe((progress) => this.progress.set(progress));
    }
  }

  protected lookForRival(): void {
    this.waiting.set(true);
    this.startError.set(null);

    this.labsApi.joinDuel(this.slug, this.sessionId!).subscribe({
      next: (lab) => {
        if (lab) {
          this.waiting.set(false);
          this.startedLab.set(lab);
        } else if (this.waiting()) {
          this.duelTimer = setTimeout(() => this.lookForRival(), DUEL_POLL_MS);
        }
      },
      error: (err: HttpErrorResponse) => {
        this.waiting.set(false);
        this.startError.set(err.error?.detail ?? 'Could not start the duel. Please try again.');
      },
    });
  }

  protected stopLooking(): void {
    if (this.waiting()) {
      clearTimeout(this.duelTimer);
      this.waiting.set(false);
      this.labsApi.leaveDuelQueue().subscribe();
    }
  }

  protected startLab(): void {
    this.starting.set(true);
    this.startError.set(null);

    this.labsApi.start(this.slug, this.sessionId).subscribe({
      next: (lab) => {
        this.starting.set(false);
        this.startedLab.set(lab);
      },
      error: (err: HttpErrorResponse) => {
        this.starting.set(false);

        if (err.status === 409) {
          this.startError.set(err.error?.detail ?? 'You have reached the limit of active labs.');
        } else {
          this.startError.set('Could not start the lab. Please try again.');
        }
      },
    });
  }

  // A correct flag in the lab panel: mark it found without asking the server again.
  protected onFlagFound(response: SubmitFlagResponse): void {
    this.progress.update((current) => {
      const found = new Set(current?.foundFlags ?? []);
      if (response.flagKey) {
        found.add(response.flagKey);
      }
      return {
        foundFlags: [...found],
        totalFlags: response.totalCount ?? current?.totalFlags ?? this.flags().length,
        completed: response.roomCompleted ?? current?.completed ?? false,
      };
    });
  }

  protected copy(field: string, value: string): void {
    navigator.clipboard?.writeText(value).then(() => {
      this.copiedField.set(field);
      setTimeout(() => this.copiedField.set(null), 1500);
    });
  }

  // The lab was stopped here, or the server no longer knows it: show the start button again.
  protected onLabEnded(labId: string, gone = false): void {
    this.startedLab.set(null);
    this.myLabs.update((list) => list.filter((lab) => lab.id !== labId));
    this.startError.set(gone ? 'This lab no longer exists.' : null);
  }

  private loadMyLabs(): void {
    this.labsApi.getMine().subscribe((labs) => this.showLabs(labs));
  }

  private showLabs(labs: Lab[]): void {
    this.myLabs.set(labs);
    this.startedLab.update((started) => labs.find((lab) => lab.id === started?.id) ?? started);
  }
}

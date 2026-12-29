import { Component, DestroyRef, computed, effect, inject, signal } from '@angular/core';
import { RoomsApi } from '../../core/api/rooms-api';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { LabsApi } from '../../core/api/labs-api';
import { SessionsApi } from '../../core/api/sessions-api';
import { UsersApi } from '../../core/api/users-api';
import { DesktopApi, kaliPage } from '../../core/api/desktop-api';
import { LiveSessions } from '../../core/live/live-sessions';
import { AuthStore } from '../../core/auth/auth-store';
import { Lab, SubmitFlagResponse } from '../../core/api/lab.model';
import { Room, RoomProgress } from '../../core/api/room.model';
import { AiAnswers, SessionStatus, StudentSession } from '../../core/api/session.model';
import { RoomOrder } from '../../core/room-order';
import { RoomStars } from '../../core/room-stars';
import { RunningLabs } from '../../core/running-labs';
import { HttpErrorResponse } from '@angular/common/http';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { EMPTY, MonoTypeOperatorFunction, Observable, catchError, defer, filter, fromEvent, merge, of, startWith, switchMap, tap } from 'rxjs';
import { Back } from '../../shared/back/back';
import { LabPanel } from '../../shared/lab-panel/lab-panel';
import { Icon } from '../../shared/icon/icon';
import { Countdown } from '../../shared/countdown/countdown';
import { RoomStrip } from '../../shared/room-strip/room-strip';
import { megabytes, memoryOf } from '../../shared/room-memory';
import { count } from '../../shared/cells';
import { HiddenFlags } from '../../shared/hidden-flags/hidden-flags';
import { Level } from '../../shared/level/level';
import { categoryName, findRooms, readLine } from '../../shared/room-filter/room-catalog';

const DUEL_POLL_MS = 3000;

// The session the last room was in, so that its line of rooms stands still while the next room loads.
let lastSession: { userId?: string; session: StudentSession } | null = null;

@Component({
  imports: [Back, RouterLink, LabPanel, HiddenFlags, Icon, Level, Countdown, RoomStrip],
  selector: 'app-room-detail',
  styleUrl: './room-detail.scss',
  templateUrl: './room-detail.html',
})
export class RoomDetail {
  private readonly roomsApi = inject(RoomsApi);
  private readonly sessionsApi = inject(SessionsApi);
  private readonly params = inject(ActivatedRoute).snapshot.paramMap;
  protected readonly slug = this.params.get('slug')!;
  // Set when a student opens the room from a session; null when a teacher tries the room.
  protected readonly sessionId = this.params.get('sessionId');
  protected readonly sessionName = signal('');
  // What the student may still ask the AI of this session; null when nothing is counted.
  protected readonly aiAnswers = signal<AiAnswers | null>(null);
  // All the rooms of the session, for the line above the room.
  protected readonly session = signal<StudentSession | null>(null);
  protected readonly place = computed(() => (this.session()?.rooms.findIndex((room) => room.slug === this.slug) ?? -1) + 1);
  protected readonly status = signal<SessionStatus>('Open');
  // Labs can be started only while the session runs.
  protected readonly canStart = computed(() => this.status() === 'Open');
  // The session offers Kali in the browser, or the server to a teacher who tries the room.
  protected readonly hasDesktop = signal(false);
  protected readonly kaliPage = kaliPage;
  private readonly desktopApi = inject(DesktopApi);
  private readonly labsApi = inject(LabsApi);
  private readonly usersApi = inject(UsersApi);
  protected readonly authStore = inject(AuthStore);
  protected readonly stars = inject(RoomStars);

  // Null until the server answered. Before that the page cannot know whether to offer a new lab.
  private readonly myLabs = signal<Lab[] | null>(null);
  protected readonly labsLoaded = computed(() => this.myLabs() !== null || !this.authStore.isLoggedIn());
  // What the user did here so far: labs started or stopped, flags found. An answer asked for before
  // the last one is old and would undo it on the screen.
  private changes = 0;
  protected readonly room = signal<Room | null>(null);
  protected readonly notFound = signal(false);
  // The rooms before and after this one, in the order of the list the teacher came from; null while it is not known.
  private readonly order = signal<string[]>([]);
  protected readonly neighbours = computed(() => {
    const place = this.order().indexOf(this.slug);
    return place < 0 ? null : { before: this.order()[place - 1], after: this.order()[place + 1] };
  });
  // The user's progress in this room; null when logged out or not loaded yet.
  protected readonly progress = signal<RoomProgress | null>(null);
  protected readonly starting = signal(false);
  // Looking for a classmate to play a duel with.
  protected readonly waiting = signal(false);
  protected readonly isDuel = computed(() => (this.room()?.players ?? 1) > 1 && this.sessionId !== null);
  private duelTimer?: ReturnType<typeof setTimeout>;
  protected readonly startError = signal<string | null>(null);
  protected readonly activeLab = computed(() =>
    this.myLabs()?.find((lab) => lab.roomSlug === this.slug && (lab.sessionId ?? null) === this.sessionId)
  );

  protected readonly flags = computed(() => this.room()?.flags ?? []);
  protected readonly foundKeys = computed(() => new Set(this.progress()?.foundFlags ?? []));
  protected readonly foundFlags = computed(() => this.flags().filter((f) => this.foundKeys().has(f.key)));
  protected readonly foundCount = computed(() => this.foundFlags().length);
  // A student does not get the flags that a room hides, only their number.
  protected readonly totalFlags = computed(() => (this.room()?.hiddenFlags && this.progress()?.totalFlags) || this.flags().length);
  protected readonly completed = computed(() => this.progress()?.completed ?? false);
  protected readonly flagsTitle = computed(() => {
    const total = count(this.totalFlags(), 'flag');
    return this.foundCount() ? `${this.foundCount()} of ${total} found` : `${total} to find`;
  });
  protected readonly starred = computed(() => this.stars.slugs().has(this.slug));

  // "Forensics, 35 points, best in Kali", after the level. The topic comes only to teachers.
  protected readonly facts = computed(() => {
    const room = this.room()!;
    return [
      categoryName(room.category), room.topic, count(room.points, 'point'),
      room.isMachine ? 'only in Kali' : room.needsKali ? 'best in Kali' : 'a browser is enough',
    ].filter(Boolean).join(', ');
  });

  // Only a teacher gets the numbers.
  protected readonly cost = computed(() => {
    const room = this.room()!;
    const memory = memoryOf(room);
    if (!memory) {
      return null;
    }
    const most = `${megabytes(memory.most)} at most`;
    const text = room.resources!.memoryMb === null ? most : `about ${megabytes(memory.usual)}, ${most}`;
    const cores = room.resources!.maxCpu;
    return `Memory for each student: ${text}. A lab may use ${count(cores, 'processor core')}.${room.usesAi ? ' It also uses an AI model, on the server or through your API key.' : ''}`;
  });

  // The description may hold several paragraphs, separated by a blank line.
  protected readonly paragraphs = computed(() =>
    (this.room()?.description ?? '').split(/\n\s*\n/).map((p) => p.trim()).filter((p) => p.length > 0)
  );

  // Which value of the starting account was just copied.
  protected readonly copiedField = signal<string | null>(null);

  constructor() {
    inject(DestroyRef).onDestroy(() => this.stopLooking());
    const runningLabs = inject(RunningLabs);
    effect(() => {
      const labs = this.myLabs();
      if (labs) {
        runningLabs.show(labs);
      }
    });
    const failed = () => this.notFound.set(true);

    if (this.sessionId) {
      const userId = this.authStore.claims()?.sub;
      if (lastSession?.session.id === this.sessionId && lastSession.userId === userId) {
        this.session.set(lastSession.session);
      }
      // Again after every change in the session: the teacher may have paused it, or given the labs more time.
      const live = inject(LiveSessions);
      live.answers.pipe(filter(({ sessionId }) => sessionId === this.sessionId), takeUntilDestroyed())
        .subscribe(({ used, limit }) => this.aiAnswers.update((now) => now && { used, limit }));
      live
        .watch(() => merge(this.loadMyLabs(), this.loadSessionRoom(this.sessionId!), this.loadSession(this.sessionId!)), this.sessionId)
        .pipe(takeUntilDestroyed())
        .subscribe();
      return;
    }

    this.roomsApi.getBySlug(this.slug).subscribe({
      next: (room) => {
        this.room.set(room);
        if (room.needsKali) {
          this.desktopApi.get(null).subscribe(({ isOffered }) => this.hasDesktop.set(!!isOffered));
        }
      },
      error: failed,
    });
    this.order.set(inject(RoomOrder).around(this.slug));
    if (!this.order().length && this.authStore.role() === 'Teacher') {
      this.roomsApi.getAll().pipe(catchError(() => EMPTY)).subscribe((rooms) => this.order.set(findRooms(rooms, readLine('', [])).map((room) => room.slug)));
    }
    if (this.authStore.isLoggedIn()) {
      const load = () => merge(this.loadMyLabs(), this.usersApi.getMyRoomProgress(this.slug)
        .pipe(catchError(() => EMPTY), this.ifStillCurrent(), tap((progress) => this.progress.set(progress))));
      // Again when the teacher comes back to this tab: they may have sent a flag from the tab of Kali.
      fromEvent(window, 'focus').pipe(startWith(null), switchMap(load), takeUntilDestroyed()).subscribe();
    }
  }

  protected lookForRival(): void {
    this.waiting.set(true);
    this.startError.set(null);

    this.labsApi.joinDuel(this.slug, this.sessionId!).subscribe({
      next: (lab) => {
        if (lab) {
          this.waiting.set(false);
          this.addLab(lab);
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
        this.addLab(lab);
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
    this.changes++;
    this.session.update((session) => session && {
      ...session,
      rooms: session.rooms.map((room) => (room.slug === this.slug ? { ...room, foundFlags: response.foundCount ?? room.foundFlags } : room)),
    });
    // A hidden flag shows its name as soon as it is found.
    this.room.update((room) => room && response.flagKey && !room.flags?.some((flag) => flag.key === response.flagKey)
      ? { ...room, flags: [...(room.flags ?? []), { key: response.flagKey, title: response.flagTitle ?? '', hint: '' }] } : room);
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
    this.changes++;
    this.myLabs.update((list) => list?.filter((lab) => lab.id !== labId) ?? null);
    this.startError.set(gone ? 'This lab no longer exists.' : null);
  }

  private addLab(lab: Lab): void {
    this.changes++;
    this.myLabs.update((list) => [lab, ...(list ?? []).filter((other) => other.id !== lab.id)]);
  }

  private loadMyLabs(): Observable<unknown> {
    return this.labsApi.getMine().pipe(
      // Without an answer the start button is still offered; the server refuses a second lab anyway.
      catchError(() => of(this.myLabs() ?? [])),
      this.ifStillCurrent(),
      tap((labs) => this.myLabs.set(labs)),
    );
  }

  private loadSession(sessionId: string): Observable<unknown> {
    return this.sessionsApi.getMySession(sessionId).pipe(
      // Without the line of rooms the page still works.
      catchError(() => EMPTY),
      tap((session) => {
        this.session.set(session);
        lastSession = { userId: this.authStore.claims()?.sub, session };
      }),
    );
  }

  private loadSessionRoom(sessionId: string): Observable<unknown> {
    return this.sessionsApi.getMyRoom(sessionId, this.slug).pipe(
      this.ifStillCurrent(),
      tap({
        next: (response) => {
          this.room.set(response.room);
          this.progress.set(response.progress);
          this.sessionName.set(response.sessionName);
          this.status.set(response.status);
          this.hasDesktop.set(response.hasDesktop);
          this.aiAnswers.set(response.aiAnswers);
        },
        error: (err: HttpErrorResponse) => this.notFound.set(err.status >= 400 && err.status < 500),
      }),
    );
  }

  // Drops an answer when the user did something after the question.
  private ifStillCurrent<T>(): MonoTypeOperatorFunction<T> {
    return (source) =>
      defer(() => {
        const before = this.changes;
        return source.pipe(filter(() => before === this.changes));
      });
  }
}

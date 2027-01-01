import { Component, DestroyRef, ElementRef, afterNextRender, computed, effect, inject, Injector, linkedSignal, signal, viewChild } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { Observable, catchError, finalize, throwError } from 'rxjs';
import { SessionsApi } from '../../core/api/sessions-api';
import { LogEntry, ServerCheck, SessionBoard as Board } from '../../core/api/session.model';
import { LiveSessions } from '../../core/live/live-sessions';
import { count } from '../../shared/cells';
import { Countdown } from '../../shared/countdown/countdown';
import { downloadCsv } from '../../shared/csv';
import { addLabel, formatClock } from '../../shared/lab-panel/time-left';
import { MessageList } from '../../shared/message-list/message-list';
import { Selection, alertsOf, clock, dayAndClock, labsAtWork, logText, readStudents, statusOf } from './board';
import { BoardLines } from './board-lines';
import { BoardPanel } from './board-panel';
import { ServerReady } from './server-ready/server-ready';
import { FOLD_MS, TimeChange } from './time-change';
import { AnswersEach, answers } from '../../shared/answers-each/answers-each';
import { Back } from '../../shared/back/back';
import { levelName } from '../../shared/room-filter/room-catalog';

const MINUTE = 60_000;

type Question = 'time' | 'close' | 'delete';

@Component({
  imports: [AnswersEach, Back, RouterLink, BoardLines, BoardPanel, Countdown, MessageList, ServerReady, TimeChange],
  selector: 'app-session-board',
  styleUrl: './session-board.scss',
  templateUrl: './session-board.html',
})
export class SessionBoard {
  protected readonly answers = answers;
  protected readonly levelName = levelName;
  private readonly sessionsApi = inject(SessionsApi);
  private readonly router = inject(Router);
  private readonly id = inject(ActivatedRoute).snapshot.paramMap.get('id')!;

  protected readonly count = count;
  protected readonly clock = clock;
  protected readonly board = signal<Board | null>(null);
  protected readonly check = signal<ServerCheck | null>(null);
  protected readonly checking = signal(false);
  protected readonly busy = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly selected = signal<Selection | null>(null);
  protected readonly log = signal<LogEntry[]>([]);
  // What was pressed and waits for an answer.
  protected readonly asking = signal<Question | null>(null);
  // The question under the buttons. It stays there until its place has closed.
  protected readonly question = linkedSignal<Question | null, Question | null>({
    source: this.asking,
    computation: (asking, before) => asking ?? before?.value ?? null,
  });
  private readonly panel = viewChild(BoardPanel);
  private readonly details = viewChild<ElementRef<HTMLElement>>('details');
  private readonly injector = inject(Injector);

  private readonly ticking = signal(Date.now());
  // The moment the board shows: it stands still while the session is paused, and after its end.
  protected readonly now = computed(() => {
    const board = this.board();
    const still = board?.closedAt ?? board?.pausedAt;
    return still ? Date.parse(still) : this.ticking();
  });

  protected readonly running = computed(() => ['Open', 'Paused'].includes(this.board()?.session.status ?? ''));
  protected readonly students = computed(() => (this.board() ? readStudents(this.board()!) : []));
  protected readonly statuses = computed(() => new Map(this.students().map((s) => [s.id, statusOf(s, this.board()!, this.now())])));
  protected readonly alerts = computed(() => alertsOf(this.board()!, this.students(), this.statuses(), this.now()));
  // The labs at work, in one sentence; null when nothing can be added to any of them.
  protected readonly labs = computed(() => {
    const labs = labsAtWork(this.students());
    const minutes = this.board()!.labExtendMinutes;
    if (!labs.length || !minutes) {
      return null;
    }
    const [first] = labs;
    const canGet = labs.some(({ lab }) => lab.canGetMinutes > 0);
    const at = dayAndClock(Date.parse(first.lab.stopsAt), this.now());
    return {
      text: labs.length === 1 ? `One lab runs now. It stops at ${at}, for ${first.student.name}.`
        : `${labs.length} labs run now. The first one stops at ${at}, for ${first.student.name}.`,
      add: canGet ? `${addLabel(minutes)}${labs.length > 1 ? ' to all' : ''}` : null,
    };
  });
  protected readonly points = computed(() => this.board()!.rooms.reduce((sum, room) => sum + room.points, 0));

  // ---- the time ----
  protected readonly length = computed(() => formatClock(this.board()!.session.durationMinutes * MINUTE));
  protected readonly endsAt = computed(() => Date.parse(this.board()!.session.endsAt ?? ''));
  protected readonly elapsed = computed(() => {
    const { openedAt, status } = this.board()!.session;
    if (!openedAt || status === 'Closed') {
      return openedAt ? 100 : 0;
    }
    const start = Date.parse(openedAt);
    return Math.min(100, (100 * (this.now() - start)) / Math.max(1, this.endsAt() - start));
  });
  protected readonly opened = computed(() => {
    const { openedAt } = this.board()!.session;
    return openedAt ? `Started ${dayAndClock(Date.parse(openedAt), this.ticking())}` : 'Not started yet';
  });
  protected readonly ends = computed(() => {
    const { status } = this.board()!.session;
    if (status === 'Draft') {
      return '';
    }
    return status === 'Closed' ? `Closed ${dayAndClock(this.now(), this.ticking())}` : `Ends ${dayAndClock(this.endsAt(), this.ticking())}`;
  });

  // ---- before it opens ----
  protected readonly needsKali = computed(() => this.board()!.rooms.some((room) => room.needsKali));
  protected readonly kali = computed(() => {
    if (this.check()?.hasDesktop) {
      return '. Every student gets a Kali desktop';
    }
    return this.check() && this.needsKali() ? '. Students use their own Kali' : '';
  });

  constructor() {
    effect((onCleanup) => {
      if (!this.asking()) {
        const closed = setTimeout(() => this.question.set(null), FOLD_MS);
        onCleanup(() => clearTimeout(closed));
      }
    });
    const timer = setInterval(() => this.ticking.set(Date.now()), 1000);
    inject(DestroyRef).onDestroy(() => clearInterval(timer));

    inject(LiveSessions)
      .watch(() => this.sessionsApi.getBoard(this.id).pipe(catchError((err) => this.onLoadError(err))), this.id)
      .pipe(takeUntilDestroyed())
      .subscribe((board) => {
        this.board.set(board);
        // Every time, because another class can open or close meanwhile.
        // Later only the limit of the AI answers matters, and nobody else changes it.
        if (board.session.status === 'Draft' || (!this.check() && board.session.status !== 'Closed')) {
          this.loadCheck();
        }
        this.loadLog();
      });
  }

  protected ask(question: Question): void {
    this.asking.update((asking) => (asking === question ? null : question));
  }

  protected change(action: 'open' | 'pause' | 'resume' | 'close'): void {
    this.run(this.sessionsApi.change(this.id, action), () => this.asking.set(null));
  }

  protected setDesktop(on: boolean): void {
    this.run(this.sessionsApi.setDesktop(this.id, on), () => this.loadCheck());
  }

  protected setAnswers(each: number): void {
    // At once, so the next press counts from it.
    this.check.update((check) => check?.ai?.key ? { ...check, ai: { ...check.ai, key: { ...check.ai.key, answersEach: each } } } : check);
    this.run(this.sessionsApi.setAiAnswers(this.id, each), () => this.loadCheck());
  }

  protected extend(minutes: number): void {
    this.run(this.sessionsApi.extend(this.id, minutes), () => this.asking.set(null));
  }

  protected extendStudent(minutes: number): void {
    const selected = this.selected();
    if (selected?.kind === 'student') {
      this.run(this.sessionsApi.extend(this.id, minutes, selected.id), () => this.panel()?.changingTime.set(false));
    }
  }

  // Null for all the labs.
  protected extendLabs(labId: string | null): void {
    this.run(this.sessionsApi.extendLabs(this.id, labId));
  }

  protected sendHint(event: Event, input: HTMLInputElement): void {
    event.preventDefault();
    const text = input.value.trim();
    if (text) {
      this.run(this.sessionsApi.sendHint(this.id, text), () => (input.value = ''));
    }
  }

  protected remove(): void {
    this.run(this.sessionsApi.delete(this.id), () => this.router.navigate(['/sessions']));
  }

  protected select(selection: Selection | null): void {
    this.log.set([]);
    this.selected.set(selection);
    this.loadLog();
    if (selection) {
      afterNextRender(() => this.showDetails(), { injector: this.injector });
    }
  }

  // Next to the students the details are always in sight. On a narrow screen they are under them, maybe far down.
  private showDetails(): void {
    const details = this.details()?.nativeElement;
    if (details && details.getBoundingClientRect().top > window.innerHeight * 0.6) {
      details.scrollIntoView({ behavior: 'smooth' });
    }
  }

  protected saveResults(board: Board): void {
    const states = new Map(board.students.map((state) => [state.studentId, state]));
    downloadCsv(`${board.session.groupName} - ${board.session.name}.csv`, [
      ['Name', 'Points', ...board.rooms.map((r) => `${r.title} (of ${r.flags.length})`), 'Wrong flags', 'Flags from colleagues'],
      ...board.rows.map((row) => {
        const state = states.get(row.studentId);
        return [row.name, row.points, ...row.found, state?.wrongFlags ?? 0, state?.flagsFrom.join('; ') ?? ''];
      }),
    ]);
  }

  // Asked for again, so the file has everything until this moment.
  protected saveLog(): void {
    const selected = this.selected();
    const student = selected?.kind === 'student' && this.students().find((s) => s.id === selected.id);
    if (student) {
      this.sessionsApi.getLog(this.id, student.id).subscribe((log) =>
        downloadCsv(`${student.name} - log.csv`, [
          ['Time', 'Room', 'Event'],
          ...log.map((entry) => [new Date(entry.at).toLocaleString('sv'), entry.room, logText(entry)]),
        ]));
    }
  }

  protected loadCheck(): void {
    this.checking.set(true);
    // Without an answer the last one stays, and the session can be opened.
    this.sessionsApi.checkServer(this.id).pipe(finalize(() => this.checking.set(false)))
      .subscribe({ next: (check) => this.check.set(check), error: () => undefined });
  }

  private loadLog(): void {
    const selected = this.selected();
    if (selected?.kind === 'student') {
      this.sessionsApi.getLog(this.id, selected.id).subscribe((log) => {
        // Another student may have been pressed since.
        if (this.selected() === selected) {
          this.log.set([...log].reverse());
        }
      });
    }
  }

  private run(request: Observable<void>, done?: () => void): void {
    this.busy.set(true);
    this.errorMessage.set(null);
    request.subscribe({
      next: () => {
        this.busy.set(false);
        done?.();
      },
      error: (err: HttpErrorResponse) => {
        this.busy.set(false);
        this.errorMessage.set(err.error?.detail ?? 'That did not work. Please try again.');
      },
    });
  }

  private onLoadError(err: HttpErrorResponse): Observable<never> {
    if (err.status === 404) {
      this.board.set(null);
      this.errorMessage.set('This session does not exist.');
    }
    return throwError(() => err);
  }
}

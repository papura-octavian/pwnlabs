import { Component, DestroyRef, computed, effect, inject, linkedSignal, signal, viewChild } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { Observable, catchError, throwError } from 'rxjs';
import { SessionsApi } from '../../core/api/sessions-api';
import { LogEntry, ServerCheck, SessionBoard as Board } from '../../core/api/session.model';
import { LiveSessions } from '../../core/live/live-sessions';
import { count } from '../../shared/cells';
import { Countdown } from '../../shared/countdown/countdown';
import { downloadCsv } from '../../shared/csv';
import { Icon } from '../../shared/icon/icon';
import { formatClock } from '../../shared/lab-panel/time-left';
import { MessageList } from '../../shared/message-list/message-list';
import { Selection, alertsOf, clock, dayAndClock, logText, readStudents, statusOf } from './board';
import { BoardLines } from './board-lines';
import { BoardPanel } from './board-panel';
import { FOLD_MS, TimeChange } from './time-change';

const MINUTE = 60_000;

type Question = 'time' | 'close' | 'delete';

@Component({
  imports: [RouterLink, BoardLines, BoardPanel, Countdown, Icon, MessageList, TimeChange],
  selector: 'app-session-board',
  styleUrl: './session-board.scss',
  templateUrl: './session-board.html',
})
export class SessionBoard {
  private readonly sessionsApi = inject(SessionsApi);
  private readonly router = inject(Router);
  private readonly id = inject(ActivatedRoute).snapshot.paramMap.get('id')!;

  protected readonly count = count;
  protected readonly clock = clock;
  protected readonly board = signal<Board | null>(null);
  protected readonly check = signal<ServerCheck | null>(null);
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
    return openedAt ? `Opened ${dayAndClock(Date.parse(openedAt), this.ticking())}` : 'Not opened yet';
  });
  protected readonly ends = computed(() => {
    const { status } = this.board()!.session;
    if (status === 'Draft') {
      return '';
    }
    return status === 'Closed' ? `Closed ${dayAndClock(this.now(), this.ticking())}` : `Ends ${dayAndClock(this.endsAt(), this.ticking())}`;
  });

  // What would go wrong with this session on this server, in words. The problems come first.
  protected readonly checks = computed(() => {
    const check = this.check();
    if (!check) {
      return [];
    }
    const { studentCount: students, labLimit, desktopLimit, memoryNeededMb, memoryTotalMb, missingRooms } = check;
    const checks: { ok: boolean; title: string; text: string }[] = [];
    if (students === 0) {
      checks.push({ ok: false, title: 'The group has no students yet', text: 'Add them on the page of the group.' });
    }
    checks.push(labLimit < students
      ? {
        ok: false, title: `${count(labLimit, 'lab')} at once, for ${count(students, 'student')}`,
        text: `Raise Labs:MaxActiveLabsServer in the server settings. Until then, ${count(students - labLimit, 'student')} cannot start a lab.`,
      }
      : { ok: true, title: 'Enough labs', text: `${count(labLimit, 'lab')} can run at once.` });
    if (desktopLimit !== null) {
      checks.push(desktopLimit < students
        ? {
          ok: false, title: `${count(desktopLimit, 'Kali desktop')}, for ${count(students, 'student')}`,
          text: `${students - desktopLimit} of them need their own tools.`,
        }
        : { ok: true, title: 'Enough Kali desktops', text: `${count(desktopLimit, 'student')} can have Kali in the browser at once.` });
    }
    const enough = memoryNeededMb <= memoryTotalMb;
    checks.push({
      ok: enough, title: enough ? 'Enough memory' : 'Not enough memory',
      text: `The labs may need ${gigabytes(memoryNeededMb)}, and the server has ${gigabytes(memoryTotalMb)}.`,
    });
    checks.push(missingRooms.length
      ? { ok: false, title: 'Some rooms are not installed', text: `They cannot start here: ${missingRooms.join(', ')}.` }
      : { ok: true, title: 'All rooms are installed', text: 'Every room of this session can start.' });
    return checks.sort((a, b) => Number(a.ok) - Number(b.ok));
  });
  protected readonly checksPass = computed(() => this.checks().every((check) => check.ok));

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
        if (board.session.status === 'Draft' && !this.check()) {
          this.sessionsApi.checkServer(this.id).subscribe((check) => this.check.set(check));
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

  protected extend(minutes: number): void {
    this.run(this.sessionsApi.extend(this.id, minutes), () => this.asking.set(null));
  }

  protected extendStudent(minutes: number): void {
    const selected = this.selected();
    if (selected?.kind === 'student') {
      this.run(this.sessionsApi.extend(this.id, minutes, selected.id), () => this.panel()?.changingTime.set(false));
    }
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

function gigabytes(megabytes: number): string {
  return `${(megabytes / 1024).toFixed(1)} GB`;
}

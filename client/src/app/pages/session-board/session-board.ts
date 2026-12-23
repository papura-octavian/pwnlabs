import { Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { Observable, catchError, throwError } from 'rxjs';
import { SessionsApi } from '../../core/api/sessions-api';
import { BoardRow, LogEntry, ServerCheck, SessionBoard as Board } from '../../core/api/session.model';
import { LiveSessions } from '../../core/live/live-sessions';
import { downloadCsv } from '../../shared/csv';
import { formatDuration } from '../../shared/duration';
import { MessageList } from '../../shared/message-list/message-list';
import { SessionTimeline } from './session-timeline';

const LOG_TEXT: Record<LogEntry['type'], string> = {
  LabStarted: 'Started the lab',
  LabStopped: 'Lab stopped',
  WrongFlag: 'Wrong flag',
  FlagFound: 'Found',
  RoomCompleted: 'Completed the room',
  ForeignFlag: 'Sent a flag that belongs to',
  DesktopStarted: 'Started Kali',
  ScreenWatched: 'You watched the screen',
};

@Component({
  imports: [RouterLink, DatePipe, SessionTimeline, MessageList],
  selector: 'app-session-board',
  styleUrl: './session-board.scss',
  templateUrl: './session-board.html',
})
export class SessionBoard {
  private readonly sessionsApi = inject(SessionsApi);
  private readonly router = inject(Router);
  private readonly id = inject(ActivatedRoute).snapshot.paramMap.get('id')!;

  protected readonly formatDuration = formatDuration;
  protected readonly board = signal<Board | null>(null);
  protected readonly check = signal<ServerCheck | null>(null);
  protected readonly busy = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly selected = signal<BoardRow | null>(null);
  protected readonly log = signal<LogEntry[]>([]);

  protected readonly states = computed(() => new Map(this.board()?.students.map((s) => [s.studentId, s])));
  protected readonly running = computed(() => ['Open', 'Paused'].includes(this.board()?.session.status ?? ''));

  // What would go wrong with this session on this server, in words.
  protected readonly problems = computed(() => {
    const check = this.check();
    if (!check) {
      return [];
    }
    const problems: string[] = [];
    if (check.studentCount === 0) {
      problems.push('The group has no students yet.');
    }
    if (check.labLimit < check.studentCount) {
      problems.push(`${check.studentCount} students, but only ${check.labLimit} labs can run at once. ` +
        'Raise Labs:MaxActiveLabsServer in the server settings.');
    }
    if (check.memoryNeededMb > check.memoryTotalMb) {
      problems.push(`The labs may need ${gigabytes(check.memoryNeededMb)}, and the server has ${gigabytes(check.memoryTotalMb)}.`);
    }
    if (check.desktopLimit !== null && check.desktopLimit < check.studentCount) {
      problems.push(`Only ${check.desktopLimit} students can have Kali in the browser at once. The others need their own tools.`);
    }
    if (check.missingRooms.length) {
      problems.push(`Not installed on this server: ${check.missingRooms.join(', ')}.`);
    }
    return problems;
  });

  constructor() {
    inject(LiveSessions)
      .watch(() => this.sessionsApi.getBoard(this.id).pipe(catchError((err) => this.onLoadError(err))), this.id)
      .pipe(takeUntilDestroyed())
      .subscribe((board) => {
        this.board.set(board);
        if (board.session.status === 'Draft' && !this.check()) {
          this.sessionsApi.checkServer(this.id).subscribe((check) => this.check.set(check));
        }
        const row = this.selected();
        if (row) {
          this.loadLog(row);
        }
      });
  }

  protected change(action: 'open' | 'pause' | 'resume' | 'close'): void {
    if (action === 'close' && !confirm('Close the session? All its labs stop, and students can no longer send flags.')) {
      return;
    }
    this.run(this.sessionsApi.change(this.id, action));
  }

  protected extend(minutes: number, studentId?: string): void {
    this.run(this.sessionsApi.extend(this.id, minutes, studentId));
  }

  protected sendHint(event: Event, input: HTMLInputElement): void {
    event.preventDefault();
    const text = input.value.trim();
    if (text) {
      this.run(this.sessionsApi.sendHint(this.id, text), () => (input.value = ''));
    }
  }

  protected remove(): void {
    if (confirm('Delete this session, with all its results? This cannot be undone.')) {
      this.run(this.sessionsApi.delete(this.id), () => this.router.navigate(['/sessions']));
    }
  }

  protected toggleLog(row: BoardRow): void {
    if (this.selected()?.studentId === row.studentId) {
      this.selected.set(null);
    } else {
      this.log.set([]);
      this.selected.set(row);
      this.loadLog(row);
    }
  }

  protected logText(entry: LogEntry): string {
    return entry.detail ? `${LOG_TEXT[entry.type]} ${entry.detail}` : LOG_TEXT[entry.type];
  }

  protected saveResults(board: Board): void {
    downloadCsv(`${board.session.groupName} - ${board.session.name}.csv`, [
      ['Name', 'Points', ...board.rooms.map((r) => `${r.title} (of ${r.flags.length})`), 'Wrong flags', 'Flags from colleagues'],
      ...board.rows.map((row) => {
        const state = this.states().get(row.studentId);
        return [row.name, row.points, ...row.found, state?.wrongFlags ?? 0, state?.flagsFrom.join('; ') ?? ''];
      }),
    ]);
  }

  protected saveLog(row: BoardRow): void {
    downloadCsv(`${row.name} - log.csv`, [
      ['Time', 'Room', 'Event'],
      ...this.log().map((entry) => [new Date(entry.at).toLocaleString('sv'), entry.room, this.logText(entry)]),
    ]);
  }

  private loadLog(row: BoardRow): void {
    this.sessionsApi.getLog(this.id, row.studentId).subscribe((log) => this.log.set(log));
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

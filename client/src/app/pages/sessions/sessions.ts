import { Component, computed, inject } from '@angular/core';
import { DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { toSignal } from '@angular/core/rxjs-interop';
import { SessionsApi } from '../../core/api/sessions-api';
import { SessionStatus } from '../../core/api/session.model';
import { LiveSessions } from '../../core/live/live-sessions';
import { count } from '../../shared/cells';
import { Countdown } from '../../shared/countdown/countdown';
import { formatDuration } from '../../shared/duration';
import { SolvedBars } from '../../shared/solved-bars/solved-bars';

@Component({
  imports: [RouterLink, DatePipe, Countdown, SolvedBars],
  selector: 'app-sessions',
  styleUrl: './sessions.scss',
  templateUrl: './sessions.html',
})
export class Sessions {
  private readonly sessionsApi = inject(SessionsApi);
  protected readonly sessions = toSignal(inject(LiveSessions).watch(() => this.sessionsApi.getAll()));
  protected readonly running = computed(() => this.withStatus('Open', 'Paused'));
  protected readonly drafts = computed(() => this.withStatus('Draft'));
  protected readonly closed = computed(() => this.withStatus('Closed'));

  protected readonly count = count;
  protected readonly formatDuration = formatDuration;

  private withStatus(...statuses: SessionStatus[]) {
    return this.sessions()?.filter((session) => statuses.includes(session.status)) ?? [];
  }
}

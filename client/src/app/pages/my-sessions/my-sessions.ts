import { Component, computed, inject } from '@angular/core';
import { DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { toSignal } from '@angular/core/rxjs-interop';
import { SessionsApi } from '../../core/api/sessions-api';
import { StudentSession } from '../../core/api/session.model';
import { LiveSessions } from '../../core/live/live-sessions';
import { Countdown } from '../../shared/countdown/countdown';

@Component({
  imports: [RouterLink, DatePipe, Countdown],
  selector: 'app-my-sessions',
  styleUrl: './my-sessions.scss',
  templateUrl: './my-sessions.html',
})
export class MySessions {
  private readonly sessionsApi = inject(SessionsApi);
  private readonly sessions = toSignal(inject(LiveSessions).watch(() => this.sessionsApi.getMine()));

  protected readonly loaded = computed(() => this.sessions() !== undefined);
  protected readonly current = computed(() => this.sessions()?.filter((s) => s.status !== 'Closed') ?? []);
  protected readonly past = computed(() => this.sessions()?.filter((s) => s.status === 'Closed') ?? []);

  protected found(session: StudentSession): string {
    const sum = (pick: (room: StudentSession['rooms'][number]) => number) => session.rooms.reduce((n, r) => n + pick(r), 0);
    return `${sum((r) => r.foundFlags)} of ${sum((r) => r.totalFlags)} flags`;
  }
}

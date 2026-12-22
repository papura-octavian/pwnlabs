import { Component, inject } from '@angular/core';
import { DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { toSignal } from '@angular/core/rxjs-interop';
import { SessionsApi } from '../../core/api/sessions-api';
import { LiveSessions } from '../../core/live/live-sessions';

@Component({
  imports: [RouterLink, DatePipe],
  selector: 'app-sessions',
  styles: '.btn { justify-self: start; } .page-header .btn { align-self: flex-start; margin-top: 10px; }',
  templateUrl: './sessions.html',
})
export class Sessions {
  private readonly sessionsApi = inject(SessionsApi);
  protected readonly sessions = toSignal(inject(LiveSessions).watch(() => this.sessionsApi.getAll()));
}

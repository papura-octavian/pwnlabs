import { Component, inject } from '@angular/core';
import { DatePipe } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { toSignal } from '@angular/core/rxjs-interop';
import { SessionsApi } from '../../core/api/sessions-api';
import { LiveSessions } from '../../core/live/live-sessions';
import { AuthStore } from '../../core/auth/auth-store';
import { Icon } from '../../shared/icon/icon';
import { Countdown } from '../../shared/countdown/countdown';

@Component({
  imports: [RouterLink, DatePipe, Countdown, Icon],
  selector: 'app-my-session',
  styleUrl: './my-session.scss',
  templateUrl: './my-session.html',
})
export class MySession {
  private readonly sessionsApi = inject(SessionsApi);
  private readonly id = inject(ActivatedRoute).snapshot.paramMap.get('id')!;
  protected readonly myId = inject(AuthStore).claims()?.sub;
  protected readonly session = toSignal(
    inject(LiveSessions).watch(() => this.sessionsApi.getMySession(this.id), this.id),
  );
}

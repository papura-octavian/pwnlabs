import { Component, inject } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { HttpErrorResponse } from '@angular/common/http';
import { toSignal } from '@angular/core/rxjs-interop';
import { catchError, of, throwError } from 'rxjs';
import { SessionsApi } from '../../core/api/sessions-api';
import { LiveSessions } from '../../core/live/live-sessions';
import { MessageAlert } from '../../core/live/message-alert';
import { AuthStore } from '../../core/auth/auth-store';
import { Icon } from '../../shared/icon/icon';
import { Countdown } from '../../shared/countdown/countdown';
import { MessageList } from '../../shared/message-list/message-list';
import { categoryName } from '../../shared/room-filter/room-catalog';

@Component({
  imports: [RouterLink, Countdown, Icon, MessageList],
  selector: 'app-my-session',
  styleUrl: './my-session.scss',
  templateUrl: './my-session.html',
})
export class MySession {
  protected readonly categoryName = categoryName;
  protected readonly alert = inject(MessageAlert);
  private readonly sessionsApi = inject(SessionsApi);
  private readonly id = inject(ActivatedRoute).snapshot.paramMap.get('id')!;
  protected readonly myId = inject(AuthStore).claims()?.sub;
  // Undefined while loading, null when there is no such session.
  protected readonly session = toSignal(inject(LiveSessions).watch(() => this.load(), this.id));

  private load() {
    return this.sessionsApi.getMySession(this.id).pipe(
      catchError((err: HttpErrorResponse) => (err.status === 404 ? of(null) : throwError(() => err))),
    );
  }
}

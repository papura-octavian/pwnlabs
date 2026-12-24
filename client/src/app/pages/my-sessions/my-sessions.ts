import { Component, computed, inject } from '@angular/core';
import { DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { toSignal } from '@angular/core/rxjs-interop';
import { SessionsApi } from '../../core/api/sessions-api';
import { StudentSession } from '../../core/api/session.model';
import { LiveSessions } from '../../core/live/live-sessions';
import { RunningLabs } from '../../core/running-labs';
import { cellOf } from '../../shared/cells';
import { Countdown } from '../../shared/countdown/countdown';
import { RoomStrip } from '../../shared/room-strip/room-strip';
import { nextRoom, progressText } from '../../shared/session-rooms';

@Component({
  imports: [RouterLink, DatePipe, Countdown, RoomStrip],
  selector: 'app-my-sessions',
  styleUrl: './my-sessions.scss',
  templateUrl: './my-sessions.html',
})
export class MySessions {
  private readonly sessionsApi = inject(SessionsApi);
  protected readonly runningLabs = inject(RunningLabs);
  private readonly sessions = toSignal(inject(LiveSessions).watch(() => this.sessionsApi.getMine()));

  protected readonly progressText = progressText;
  protected readonly loaded = computed(() => this.sessions() !== undefined);
  protected readonly current = computed(() => this.sessions()?.filter((s) => s.status !== 'Closed') ?? []);
  protected readonly past = computed(() =>
    (this.sessions() ?? []).filter((s) => s.status === 'Closed').map((s) => ({
      id: s.id,
      name: s.name,
      day: s.closedAt ?? s.endsAt,
      found: progressText(s).split(', ')[1],
      cells: s.rooms.map((room) => cellOf(room.foundFlags, room.totalFlags, room.tried)),
    })),
  );

  protected next(session: StudentSession) {
    return nextRoom(session.rooms, this.runningLabs.slugIn(session.id));
  }
}

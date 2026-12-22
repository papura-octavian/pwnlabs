import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';

export interface Desktop {
  isRunning: boolean;
  // The teacher has the screen open right now.
  isWatched: boolean;
  // The running labs, with their addresses inside Kali.
  targets: { room: string; url: string }[];
}

@Injectable({ providedIn: 'root' })
export class DesktopApi {
  private readonly http = inject(HttpClient);

  get(sessionId: string): Observable<Desktop> {
    return this.http.get<Desktop>(this.url(sessionId));
  }

  start(sessionId: string): Observable<Desktop> {
    return this.http.post<Desktop>(this.url(sessionId), {});
  }

  stop(sessionId: string): Observable<void> {
    return this.http.delete<void>(this.url(sessionId));
  }

  private url(sessionId: string): string {
    return `/api/v1/my-sessions/${sessionId}/desktop`;
  }
}

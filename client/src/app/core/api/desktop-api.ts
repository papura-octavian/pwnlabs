import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';

export interface Desktop {
  isRunning: boolean;
  // Only for a teacher: false when this server has no Kali.
  isOffered?: boolean;
}

/** Where Kali opens, in a tab of its own. */
export const kaliPage = (sessionId?: string | null): string => (sessionId ? `/my-sessions/${sessionId}/kali` : '/kali');

// The Kali of a student belongs to a session. A teacher who tries a room has one outside any session: null.
@Injectable({ providedIn: 'root' })
export class DesktopApi {
  private readonly http = inject(HttpClient);

  get(sessionId: string | null): Observable<Desktop> {
    return this.http.get<Desktop>(this.url(sessionId));
  }

  start(sessionId: string | null): Observable<Desktop> {
    return this.http.post<Desktop>(this.url(sessionId), {});
  }

  stop(sessionId: string | null): Observable<void> {
    return this.http.delete<void>(this.url(sessionId));
  }

  private url(sessionId: string | null): string {
    return sessionId ? `/api/v1/my-sessions/${sessionId}/desktop` : '/api/v1/desktop';
  }
}

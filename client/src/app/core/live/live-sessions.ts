import { Injectable, effect, inject, untracked } from '@angular/core';
import { HubConnection, HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import { EMPTY, Observable, Subject, auditTime, catchError, filter, map, merge, retry, startWith, switchMap, throwError, timer } from 'rxjs';
import { HttpErrorResponse } from '@angular/common/http';
import { AuthStore } from '../auth/auth-store';

const RETRY_MS = 3000;

// The server did not answer: ask again soon. It refused (404, 403): asking again changes nothing.
function retryLater(err: unknown): Observable<unknown> {
  const refused = err instanceof HttpErrorResponse && err.status >= 400 && err.status < 500;
  return refused ? throwError(() => err) : timer(RETRY_MS);
}

// The live connection only says which session changed; pages then load it through the normal API.
@Injectable({ providedIn: 'root' })
export class LiveSessions {
  private readonly authStore = inject(AuthStore);
  private readonly changed = new Subject<string>();
  private connection: HubConnection | null = null;

  constructor() {
    effect(() => {
      if (this.authStore.isLoggedIn()) {
        untracked(() => this.connect());
      } else {
        this.connection?.stop();
        this.connection = null;
      }
    });
  }

  // Loads now, after every change, and every 30 seconds in case the live connection is down.
  // A failed load never ends the updates: the page keeps what it shows and asks again.
  watch<T>(load: () => Observable<T>, sessionId?: string): Observable<T> {
    // A whole class starting its labs sends many changes at once: one load answers all of them.
    const changes = this.changed.pipe(filter((id) => !sessionId || !id || id === sessionId), auditTime(200), map(() => 0));
    return merge(changes, timer(30_000, 30_000)).pipe(
      startWith(0),
      switchMap(() => load().pipe(retry({ delay: retryLater }), catchError(() => EMPTY))),
    );
  }

  private connect(): void {
    if (this.connection) {
      return;
    }

    const connection = new HubConnectionBuilder()
      .withUrl('/hubs/sessions', { accessTokenFactory: () => this.authStore.freshAccessToken() })
      .withAutomaticReconnect({ nextRetryDelayInMilliseconds: () => 5000 })
      .configureLogging(LogLevel.None)
      .build();

    connection.on('changed', (id: string) => this.changed.next(id));
    connection.onreconnected(() => this.changed.next(''));
    this.connection = connection;
    connection.start().catch(() => (this.connection = null));
  }
}

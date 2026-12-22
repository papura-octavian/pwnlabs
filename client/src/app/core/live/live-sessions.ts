import { Injectable, effect, inject, untracked } from '@angular/core';
import { HubConnection, HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import { Observable, Subject, filter, firstValueFrom, map, merge, startWith, switchMap, timer } from 'rxjs';
import { AuthStore } from '../auth/auth-store';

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
  watch<T>(load: () => Observable<T>, sessionId?: string): Observable<T> {
    const changes = this.changed.pipe(filter((id) => !sessionId || id === sessionId), map(() => 0));
    return merge(changes, timer(30_000, 30_000)).pipe(startWith(0), switchMap(() => load()));
  }

  private connect(): void {
    if (this.connection) {
      return;
    }

    const connection = new HubConnectionBuilder()
      .withUrl('/hubs/sessions', { accessTokenFactory: () => this.freshToken() })
      .withAutomaticReconnect({ nextRetryDelayInMilliseconds: () => 5000 })
      .configureLogging(LogLevel.None)
      .build();

    connection.on('changed', (id: string) => this.changed.next(id));
    connection.onreconnected(() => this.changed.next(''));
    this.connection = connection;
    connection.start().catch(() => (this.connection = null));
  }

  // The access token lives 15 minutes, a lesson lives longer.
  private async freshToken(): Promise<string> {
    const expires = (this.authStore.claims() as { exp?: number } | null)?.exp ?? 0;
    return expires * 1000 > Date.now() + 5000
      ? this.authStore.accessToken()!
      : firstValueFrom(this.authStore.refreshAccessToken());
  }
}

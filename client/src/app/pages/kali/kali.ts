import { Component, ElementRef, effect, inject, signal, viewChild } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute } from '@angular/router';
import { Desktop, DesktopApi } from '../../core/api/desktop-api';
import { LiveSessions } from '../../core/live/live-sessions';
import { Icon } from '../../shared/icon/icon';
import { Screen } from '../../shared/screen/screen';
import { KaliFlags } from './kali-flags/kali-flags';

// Only the screen of Kali, in a tab of its own: its route has no bar at the top (see `bare` in app.routes.ts).
@Component({
  imports: [Icon, KaliFlags, Screen],
  selector: 'app-kali',
  styleUrl: './kali.scss',
  templateUrl: './kali.html',
  // Also when the student leaves with Esc.
  host: { '(document:fullscreenchange)': 'onFullScreenChange()' },
})
export class Kali {
  private readonly api = inject(DesktopApi);
  // Null for a teacher who tries a room.
  protected readonly sessionId = inject(ActivatedRoute).snapshot.paramMap.get('id');
  protected readonly desktop = signal<Desktop | null>(null);
  protected readonly busy = signal(false);
  // Asked to stop, not confirmed yet.
  protected readonly asking = signal(false);
  protected readonly sending = signal(false);
  private readonly keep = viewChild<ElementRef<HTMLButtonElement>>('keep');
  protected readonly message = signal('');
  private readonly screen = viewChild(Screen);
  protected readonly isFullScreen = signal(false);

  constructor() {
    // Otherwise the keys would still go to Kali, under the question.
    effect(() => this.keep()?.nativeElement.focus());
    inject(LiveSessions).watch(() => this.api.get(this.sessionId), this.sessionId ?? undefined).pipe(takeUntilDestroyed())
      .subscribe((desktop) => this.desktop.set(desktop));
  }

  protected start(): void {
    this.busy.set(true);
    this.message.set('');
    this.api.start(this.sessionId).subscribe({
      next: (desktop) => {
        this.busy.set(false);
        this.desktop.set(desktop);
      },
      error: (err: HttpErrorResponse) => {
        this.busy.set(false);
        this.message.set(err.error?.detail ?? 'Kali could not be started. Please try again.');
      },
    });
  }

  protected onFullScreenChange(): void {
    this.isFullScreen.set(document.fullscreenElement !== null);
  }

  protected stop(): void {
    this.asking.set(false);
    this.api.stop(this.sessionId).subscribe(() => this.desktop.set({ isRunning: false }));
  }

  protected toggleFlags(): void {
    this.asking.set(false);
    this.sending.update((open) => !open);
    if (!this.sending()) {
      this.screen()?.focus();
    }
  }

  protected askToStop(): void {
    this.sending.set(false);
    this.asking.set(true);
  }

  protected toggleFullScreen(): void {
    if (document.fullscreenElement) {
      document.exitFullscreen();
    } else {
      // The whole document, not only this page: a message from the teacher is drawn outside of it.
      document.documentElement.requestFullscreen();
    }
    this.screen()?.focus();
  }
}

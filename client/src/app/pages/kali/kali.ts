import { Component, ElementRef, inject, signal, viewChild } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute } from '@angular/router';
import { Desktop, DesktopApi } from '../../core/api/desktop-api';
import { LiveSessions } from '../../core/live/live-sessions';
import { Icon } from '../../shared/icon/icon';
import { Screen } from '../../shared/screen/screen';

// Only the screen of Kali, in a tab of its own: its route has no sidebar (see `bare` in app.routes.ts).
@Component({
  imports: [Icon, Screen],
  selector: 'app-kali',
  styleUrl: './kali.scss',
  templateUrl: './kali.html',
})
export class Kali {
  private readonly api = inject(DesktopApi);
  protected readonly sessionId = inject(ActivatedRoute).snapshot.paramMap.get('id')!;
  protected readonly desktop = signal<Desktop | null>(null);
  protected readonly busy = signal(false);
  protected readonly message = signal('');
  private readonly screen = viewChild(Screen);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  protected readonly toolsOpen = signal(false);

  constructor() {
    inject(LiveSessions).watch(() => this.api.get(this.sessionId), this.sessionId).pipe(takeUntilDestroyed())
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

  protected toggleTools(): void {
    this.message.set('');
    this.toolsOpen.update((open) => !open);
    if (!this.toolsOpen()) {
      this.screen()?.focus();
    }
  }

  protected stop(): void {
    if (confirm('Stop Kali? The files you saved in it are lost.')) {
      this.api.stop(this.sessionId).subscribe(() => {
        this.toolsOpen.set(false);
        this.desktop.set({ isRunning: false, isWatched: false, targets: [] });
      });
    }
  }

  protected async paste(): Promise<void> {
    try {
      this.screen()?.paste(await navigator.clipboard.readText());
      this.message.set('Sent. You can paste it with the right mouse button in Kali.');
    } catch {
      this.message.set('The browser did not allow reading the clipboard.');
    }
  }

  protected fullScreen(): void {
    // The second press leaves full screen.
    if (document.fullscreenElement) {
      document.exitFullscreen();
    } else {
      this.host.nativeElement.requestFullscreen();
    }
    this.toolsOpen.set(false);
    this.screen()?.focus();
  }
}

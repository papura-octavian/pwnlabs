import { Component, ElementRef, inject, signal, viewChild } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { Desktop, DesktopApi } from '../../core/api/desktop-api';
import { LiveSessions } from '../../core/live/live-sessions';
import { Screen } from '../../shared/screen/screen';

@Component({
  imports: [RouterLink, Screen],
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
  private readonly area = viewChild<ElementRef<HTMLElement>>('area');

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

  protected stop(): void {
    if (confirm('Stop Kali? The files you saved in it are lost.')) {
      this.api.stop(this.sessionId).subscribe(() => this.desktop.set({ isRunning: false, isWatched: false, targets: [] }));
    }
  }

  // What is copied in Kali is ready to paste here, for example a flag.
  protected copied(text: string): void {
    navigator.clipboard?.writeText(text).catch(() => undefined);
  }

  protected async paste(): Promise<void> {
    try {
      this.screen()?.paste(await navigator.clipboard.readText());
      this.message.set('Now paste it in Kali: Ctrl+V, or Ctrl+Shift+V in the terminal.');
    } catch {
      this.message.set('The browser did not allow reading the clipboard.');
    }
  }

  protected fullScreen(): void {
    this.area()?.nativeElement.requestFullscreen();
  }
}

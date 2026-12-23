import { Component, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { filter } from 'rxjs';
import { LiveSessions } from '../../core/live/live-sessions';
import { LabsApi } from '../../core/api/labs-api';
import { Lab } from '../../core/api/lab.model';
import { AuthStore } from '../../core/auth/auth-store';
import { RouterLink } from '@angular/router';
import { LabPanel } from '../../shared/lab-panel/lab-panel';

@Component({
  imports: [RouterLink, LabPanel],
  selector: 'app-my-labs',
  styleUrl: './my-labs.scss',
  templateUrl: './my-labs.html',
})

export class MyLabs {
  private readonly labsApi = inject(LabsApi);
  protected readonly isStudent = inject(AuthStore).role() === 'Student';

  protected readonly labs = signal<Lab[] | null>(null);
  // Labs removed here so far. An answer asked for before the last one would bring that lab back.
  private removals = 0;
  protected readonly errorMessage = signal<string | null>(null);

  constructor() {
    // Again after every change: labs also stop by themselves, or together with their session.
    inject(LiveSessions).watch(() => this.loadLabs()).pipe(takeUntilDestroyed()).subscribe((labs) => this.labs.set(labs));
  }

  protected removeLab(labId: string): void {
    this.removals++;
    this.labs.update((list) => list?.filter((l) => l.id !== labId) ?? null);
  }

  protected onGone(labId: string): void {
    this.removeLab(labId);
    this.errorMessage.set('This lab no longer exists.');
  }

  private loadLabs() {
    const before = this.removals;
    return this.labsApi.getMine().pipe(filter(() => before === this.removals));
  }
}

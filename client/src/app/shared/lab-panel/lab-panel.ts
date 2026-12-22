import { Component, DestroyRef, computed, inject, input, output, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { LabsApi } from '../../core/api/labs-api';
import { Lab, SubmitFlagResponse } from '../../core/api/lab.model';
import { DatePipe } from '@angular/common';
import { Icon } from '../icon/icon';
import { formatClock, formatTimeLeft } from './time-left';

// Everything a user does with one running lab: open it, submit its flag, stop it.
// Used on the room page and on the my labs page.
@Component({
  imports: [Icon, DatePipe],
  selector: 'app-lab-panel',
  styleUrl: './lab-panel.scss',
  templateUrl: './lab-panel.html',
})
export class LabPanel {
  private readonly labsApi = inject(LabsApi);

  readonly lab = input.required<Lab>();
  // The user stopped the lab.
  readonly stopped = output<string>();
  // The server no longer knows this lab (404), for example because it expired.
  readonly gone = output<string>();
  // A correct flag was submitted. The response says which flag and the progress in the room.
  readonly flagFound = output<SubmitFlagResponse>();

  protected readonly submitting = signal(false);
  protected readonly stopping = signal(false);
  protected readonly copied = signal(false);
  // Result of the last submission: true = correct, false = wrong, null = nothing sent yet.
  protected readonly flagResult = signal<boolean | null>(null);
  protected readonly errorMessage = signal<string | null>(null);
  // The last correct submission, used to say which flag it was.
  private readonly lastCorrect = signal<SubmitFlagResponse | null>(null);

  protected readonly successMessage = computed(() => {
    const result = this.lastCorrect();
    if (!result) {
      return '';
    }

    const total = result.totalCount ?? 1;
    const found = result.foundCount ?? 1;

    // A room with one flag keeps the short message.
    if (total <= 1) {
      return result.alreadyFound ? 'Correct. You already solved this room.' : 'Correct. Room solved.';
    }
    if (result.alreadyFound) {
      return `You already found this one: ${result.flagTitle}. ${found} of ${total} flags found.`;
    }
    if (result.roomCompleted && found === total) {
      return `Correct: ${result.flagTitle}. All ${total} flags found, room completed.`;
    }
    return `Correct: ${result.flagTitle}. ${found} of ${total} flags found.`;
  });

  // Finding the last flag shortens the lab. The new end comes with the answer to that flag.
  private readonly shortenedTo = signal<string | null>(null);
  protected readonly expiresAt = computed(() => this.shortenedTo() ?? this.lab().expiresAt);
  protected readonly stopsSoon = computed(() => this.shortenedTo() !== null);

  // Ticks once a second so the time left counts down.
  private readonly now = signal(Date.now());
  private readonly remainingMs = computed(() => Date.parse(this.expiresAt()) - this.now());
  protected readonly timeLeft = computed(() => formatTimeLeft(this.remainingMs()));
  protected readonly stopsIn = computed(() => formatClock(this.remainingMs()));
  protected readonly percentLeft = computed(() => {
    const total = Date.parse(this.expiresAt()) - Date.parse(this.lab().createdAt);
    return total > 0 ? Math.min(100, Math.max(0, (this.remainingMs() / total) * 100)) : 0;
  });

  constructor() {
    const timer = setInterval(() => this.now.set(Date.now()), 1000);
    inject(DestroyRef).onDestroy(() => clearInterval(timer));
  }

  protected copyAddress(): void {
    navigator.clipboard?.writeText(this.lab().url).then(() => {
      this.copied.set(true);
      setTimeout(() => this.copied.set(false), 1500);
    });
  }

  protected submitFlag(event: Event, input: HTMLInputElement): void {
    // Without FormsModule a <form> submit would reload the page, so stop it here.
    event.preventDefault();

    const flag = input.value.trim();
    if (!flag) {
      return;
    }

    this.submitting.set(true);
    this.errorMessage.set(null);

    this.labsApi.submitFlag(this.lab().id, flag).subscribe({
      next: (response) => {
        this.submitting.set(false);
        this.flagResult.set(response.correct);
        if (response.correct) {
          input.value = '';
          this.lastCorrect.set(response);
          if (response.labExpiresAt) {
            this.shortenedTo.set(response.labExpiresAt);
          }
          this.flagFound.emit(response);
        }
      },
      error: (err: HttpErrorResponse) => {
        this.submitting.set(false);
        if (err.status === 404) {
          this.gone.emit(this.lab().id);
        } else if (err.status === 429 || err.status === 409) {
          this.errorMessage.set(err.error?.detail ?? 'Too many attempts. Wait a minute and try again.');
        } else {
          this.errorMessage.set('Could not submit the flag. Please try again.');
        }
      },
    });
  }

  protected stop(): void {
    this.stopping.set(true);
    this.errorMessage.set(null);

    this.labsApi.stop(this.lab().id).subscribe({
      next: () => {
        this.stopping.set(false);
        this.stopped.emit(this.lab().id);
      },
      error: (err: HttpErrorResponse) => {
        this.stopping.set(false);
        if (err.status === 404) {
          this.gone.emit(this.lab().id);
        } else {
          this.errorMessage.set('Could not stop the lab. Please try again.');
        }
      },
    });
  }
}

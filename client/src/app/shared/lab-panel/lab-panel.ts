import { Component, DestroyRef, ElementRef, computed, inject, input, linkedSignal, output, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { LabsApi } from '../../core/api/labs-api';
import { Lab, SubmitFlagResponse } from '../../core/api/lab.model';
import { AiAnswers } from '../../core/api/session.model';
import { DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { RunningLabs } from '../../core/running-labs';
import { Icon } from '../icon/icon';
import { MoreTime } from '../more-time/more-time';
import { formatClock, formatTimeLeft } from './time-left';

// Everything a user does with one running lab: open it, send its flags, stop it. This is how the room page
// shows it; the page My labs has the same things in one line (LabCard).
@Component({
  imports: [Icon, DatePipe, MoreTime, RouterLink],
  selector: 'app-lab-panel',
  styleUrl: './lab-panel.scss',
  templateUrl: './lab-panel.html',
})
export class LabPanel {
  private readonly labsApi = inject(LabsApi);
  private readonly runningLabs = inject(RunningLabs);
  private readonly element = inject<ElementRef<HTMLElement>>(ElementRef);

  readonly lab = input.required<Lab>();
  // The room cannot be solved with a browser alone.
  readonly needsKali = input(false);
  // There is Kali in the browser, but this room does not need it.
  readonly hasKali = input(false);
  // The page of the Kali in the browser that reaches this lab; null when there is none.
  readonly kali = input<string | null>(null);
  // The AI answers of this student in the session; null when nothing is counted.
  readonly answers = input<AiAnswers | null>(null);
  protected readonly answersLeft = computed(() => Math.max(0, this.answers()!.limit - this.answers()!.used));
  // Every flag of the room was found, so stopping the lab loses nothing.
  readonly completed = input(false);
  // The user stopped the lab.
  readonly stopped = output<string>();
  // The server no longer knows this lab (404), for example because it expired.
  readonly gone = output<string>();
  // A correct flag was submitted. The response says which flag and the progress in the room.
  readonly flagFound = output<SubmitFlagResponse>();

  private readonly prefersBrowser = signal(false);
  protected readonly inKali = computed(() => this.kali() !== null && !this.prefersBrowser());
  // Kali in the browser reaches a lab by the name of its room, and only so.
  protected readonly address = computed(() => {
    const { roomSlug, isMachine, url } = this.lab();
    return !this.inKali() ? url : isMachine ? roomSlug : `http://${roomSlug}`;
  });

  protected readonly addressText = computed(() => {
    if (this.lab().isMachine) {
      return this.inKali()
        ? 'This lab is a whole machine, not only a website. Its name in Kali:'
        : 'Only the website of this machine opens here. Everything else on it answers only in the Kali of pwnlabs:';
    }
    if (this.inKali()) {
      return 'This room is best done in Kali. Use this address there:';
    }
    if (this.kali()) {
      return 'This address works only outside Kali:';
    }
    if (this.needsKali()) {
      return 'This room is best done in Kali. Open this address from your own Kali machine:';
    }
    return this.hasKali() ? 'The address of your lab, outside Kali:' : 'The address of your lab:';
  });

  protected readonly submitting = signal(false);
  protected readonly stopping = signal(false);
  // Asked to stop, not confirmed yet.
  protected readonly confirming = signal(false);
  protected readonly copied = signal(false);
  // Result of the last submission: true = correct, false = wrong, null = nothing sent yet.
  protected readonly flagResult = signal<boolean | null>(null);
  protected readonly errorMessage = signal<string | null>(null);
  // The last correct submission, used to say which flag it was.
  protected readonly lastCorrect = signal<SubmitFlagResponse | null>(null);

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
  // A lab loaded again, after the teacher added time, brings its own end.
  protected readonly expiresAt = linkedSignal(() => this.lab().expiresAt);
  protected readonly stopsSoon = signal(false);
  private readonly newExtension = linkedSignal(() => this.lab().extension ?? null);
  // Nobody needs more time for a room that is done.
  protected readonly extension = computed(() => (this.stopsSoon() ? null : this.newExtension()));

  // Ticks once a second so the time left counts down.
  private readonly now = signal(Date.now());
  protected readonly remainingMs = computed(() => Date.parse(this.expiresAt()) - this.now());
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

  protected onTimeAdded(lab: Lab): void {
    this.expiresAt.set(lab.expiresAt);
    this.newExtension.set(lab.extension ?? null);
    // The bar at the top counts the same time.
    this.runningLabs.refresh();
  }

  protected choosePlace(kali: boolean): void {
    this.prefersBrowser.set(!kali);
    this.copied.set(false);
  }

  protected copyAddress(): void {
    navigator.clipboard?.writeText(this.address()).then(() => {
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
            this.expiresAt.set(response.labExpiresAt);
            this.stopsSoon.set(true);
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

  // A flag that was found but not submitted is gone with the lab, so one wrong click must not be enough.
  protected askToStop(): void {
    if (this.completed() || this.lastCorrect()?.roomCompleted) {
      this.stop();
    } else {
      this.confirming.set(true);
      this.focus('.keep');
    }
  }

  protected keep(): void {
    this.confirming.set(false);
    this.focus('.stop');
  }

  protected focus(selector: string): void {
    setTimeout(() => this.element.nativeElement.querySelector<HTMLElement>(selector)?.focus());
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

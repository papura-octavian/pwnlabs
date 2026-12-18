import { Component, inject, input, output, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { LabsApi } from '../../core/api/labs-api';
import { Lab } from '../../core/api/lab.model';

// Everything a user does with one running lab: open it, submit its flag, stop it.
// Used on the room page and on the my labs page.
@Component({
  imports: [DatePipe],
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

  protected readonly submitting = signal(false);
  protected readonly stopping = signal(false);
  // Result of the last submission: true = correct, false = wrong, null = nothing sent yet.
  protected readonly flagResult = signal<boolean | null>(null);
  protected readonly errorMessage = signal<string | null>(null);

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
        }
      },
      error: (err: HttpErrorResponse) => {
        this.submitting.set(false);
        if (err.status === 404) {
          this.gone.emit(this.lab().id);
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

import { Component, inject, signal } from '@angular/core';
import { LabsApi } from '../../core/api/labs-api';
import { Lab } from '../../core/api/lab.model';
import { RouterLink } from '@angular/router';
import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';

@Component({
  imports: [RouterLink, DatePipe],
  selector: 'app-my-labs',
  styleUrl: './my-labs.scss',
  templateUrl: './my-labs.html',
})

export class MyLabs {
  private readonly labsApi = inject(LabsApi);

  protected readonly labs = signal<Lab[]>([]);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly stoppingLabId = signal<string | null>(null);
  protected readonly submittingLabId = signal<string | null>(null);
  // Result of the last flag submission, per lab id: true = correct, false = wrong.
  protected readonly flagResults = signal<Record<string, boolean>>({});

  constructor() {
    this.loadLabs();
  }

  protected stop(lab: Lab): void {
    this.stoppingLabId.set(lab.id);
    this.errorMessage.set(null);

    this.labsApi.stop(lab.id).subscribe({
      next: () => {
        this.removeLab(lab.id);
        this.stoppingLabId.set(null);
      },
      error: (err: HttpErrorResponse) => {
        this.stoppingLabId.set(null);

        if (err.status === 404) {
          this.removeLab(lab.id);
          this.errorMessage.set('This lab no longer exists.');
        } else {
          this.errorMessage.set('Could not stop the lab. Please try again.');
        }
      },
    });
  }

  protected submitFlag(event: Event, lab: Lab, input: HTMLInputElement): void {
    // Without FormsModule a <form> submit would reload the page, so stop it here.
    event.preventDefault();

    const flag = input.value.trim();
    if (!flag) {
      return;
    }

    this.submittingLabId.set(lab.id);
    this.errorMessage.set(null);

    this.labsApi.submitFlag(lab.id, flag).subscribe({
      next: (response) => {
        this.submittingLabId.set(null);
        this.flagResults.update((results) => ({ ...results, [lab.id]: response.correct }));
        if (response.correct) {
          input.value = '';
        }
      },
      error: (err: HttpErrorResponse) => {
        this.submittingLabId.set(null);

        if (err.status === 404) {
          this.removeLab(lab.id);
          this.errorMessage.set('This lab no longer exists.');
        } else {
          this.errorMessage.set('Could not submit the flag. Please try again.');
        }
      },
    });
  }

  protected resultFor(labId: string): boolean | undefined {
    return this.flagResults()[labId];
  }

  private removeLab(labId: string): void {
    this.labs.update((list) => list.filter((l) => l.id !== labId));
  }

  private loadLabs(): void {
    this.labsApi.getMine().subscribe((list) => this.labs.set(list));
  }
}

import { Component, computed, inject, input, output, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { Lab, LabExtension } from '../../core/api/lab.model';
import { LabsApi } from '../../core/api/labs-api';
import { addLabel } from '../lab-panel/time-left';

const MINUTE = 60_000;

// Time the user adds to their own lab: the first time at any moment, the others only in its last minutes. The server
// decides; this says what is possible now, and when.
@Component({
  selector: 'app-more-time',
  styles: `
    .line { display: flex; gap: 8px 16px; align-items: center; justify-content: space-between; min-height: 44px; }
    .error { margin-top: 8px; font-weight: 600; }
  `,
  template: `
    @let time = extension();
    <div class="line">
      <span class="muted small">{{ text() }}</span>
      @if (time.minutes > 0 && time.left !== 0) {
        <button type="button" class="btn" [class.btn-primary]="lastMinutes()" [class.btn-secondary]="!lastMinutes()"
          [disabled]="!open() || adding()" (click)="add()">{{ label() }}</button>
      }
    </div>
    @if (errorMessage(); as message) { <p class="error drop" role="alert">{{ message }}</p> }
  `,
})
export class MoreTime {
  private readonly labsApi = inject(LabsApi);

  readonly labId = input.required<string>();
  readonly extension = input.required<LabExtension>();
  readonly remainingMs = input.required<number>();
  // The lab with its new end.
  readonly added = output<Lab>();
  // The server no longer knows this lab.
  readonly gone = output<string>();

  protected readonly adding = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly lastMinutes = computed(() => this.remainingMs() <= this.extension().windowMinutes * MINUTE);
  protected readonly open = computed(() => this.extension().anyTime || this.lastMinutes());
  protected readonly label = computed(() => addLabel(this.extension().minutes));

  protected readonly text = computed(() => {
    const { minutes, left, windowMinutes, untilSessionEnds } = this.extension();
    const last = `the last ${windowMinutes} minutes`;
    if (minutes === 0) {
      return 'Runs until the session ends.';
    }
    if (left === 0) {
      return 'You added all the time you can. Your teacher can add more.';
    }
    if (!this.open()) {
      return `You can add time again when ${windowMinutes} minutes are left.`;
    }
    if (untilSessionEnds) {
      return 'Until the session ends.';
    }
    // A teacher who tries a room.
    if (left === null) {
      return this.lastMinutes() ? 'You can add time again later.' : `You can add time again in ${last}.`;
    }
    if (!this.extension().anyTime) {
      return left === 1 ? 'You can add time one last time.' : `You can add time ${left} more times.`;
    }
    return left === 1 ? 'You can add time once.'
      : left === 2 ? `You can add time twice. The second time only in ${last}.`
      : `You can add time ${left} times. After the first, only in ${last}.`;
  });

  protected add(): void {
    this.adding.set(true);
    this.errorMessage.set(null);
    this.labsApi.extend(this.labId()).subscribe({
      next: (lab) => {
        this.adding.set(false);
        this.added.emit(lab);
      },
      error: (err: HttpErrorResponse) => {
        this.adding.set(false);
        if (err.status === 404) {
          this.gone.emit(this.labId());
        } else {
          this.errorMessage.set(err.error?.detail ?? 'Could not add time. Please try again.');
        }
      },
    });
  }
}

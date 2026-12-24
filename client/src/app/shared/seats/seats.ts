import { Component, computed, input } from '@angular/core';

const MOST_SEATS = 120;

// One block for each student: full for those who fit on the server.
@Component({
  selector: 'app-seats',
  template: `@for (sits of seats(); track $index) { <i [class]="'cell ' + (sits ? 'solved' : 'copied')"></i> }`,
  styles: `
    :host { display: flex; flex-wrap: wrap; gap: 3px; }
    .cell { width: 12px; height: 19px; }
  `,
  host: { 'aria-hidden': 'true' },
})
export class Seats {
  readonly students = input.required<number>();
  readonly fits = input.required<number>();
  protected readonly seats = computed(() => Array.from({ length: Math.min(this.students(), MOST_SEATS) }, (_, i) => i < this.fits()));
}

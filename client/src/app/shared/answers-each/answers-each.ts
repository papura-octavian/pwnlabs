import { Component, input, model } from '@angular/core';

const STEP = 20;
const LEAST = 20;
const MOST = 10_000;

// The most AI answers one student gets in a session, 20 more or less with each press.
@Component({
  selector: 'app-answers-each',
  template: `
    <div role="group" [attr.aria-labelledby]="labelledby()">
      <button type="button" aria-label="20 answers less" [disabled]="disabled() || value() <= least" (click)="value.set(next(-1))">-</button>
      <output aria-live="polite">{{ value() }}</output>
      <button type="button" aria-label="20 answers more" [disabled]="disabled() || value() >= most" (click)="value.set(next(1))">+</button>
    </div>
  `,
  styles: `
    :host { display: block; }
    div { display: inline-flex; align-items: center; border: 1px solid var(--border); border-radius: var(--radius); }
    button { width: 48px; height: 48px; border: 0; background: none; color: inherit; font-size: 22px; }
    button:hover:not(:disabled) { background: var(--raised); }
    button:disabled { color: var(--muted); opacity: 0.5; }
    output { min-width: 72px; font-size: 26px; font-stretch: 112%; font-weight: 700; line-height: 48px; text-align: center; }
  `,
})
export class AnswersEach {
  readonly value = model.required<number>();
  readonly labelledby = input.required<string>();
  readonly disabled = input(false);

  protected readonly least = LEAST;
  protected readonly most = MOST;

  protected next(way: 1 | -1): number {
    return Math.min(MOST, Math.max(LEAST, this.value() + way * STEP));
  }
}

const grouped = new Intl.NumberFormat('en-US');

export const answers = (students: number, each: number) => grouped.format(students * each);

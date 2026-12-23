import { Component, DestroyRef, inject, signal } from '@angular/core';

const ROWS = 14;
const COLUMNS = 18;
const STEP_MS = 900;

type Mark = 'solved' | 'some' | 'tried' | 'tried now' | '';

// A class at work: a row for each student, a block for each room. Every moment somebody solves a room.
// It is only a picture, the same one at every visit.
@Component({
  selector: 'app-class-wall',
  styles: `
    :host {
      display: grid;
      grid-auto-rows: minmax(12px, 1fr);
      grid-template-columns: repeat(18, minmax(0, 1fr));
      gap: 5px;
      padding: 28px 32px;
      background: var(--surface);
    }
    i { border-radius: 3px; transition: background-color 0.6s; }
  `,
  template: `@for (mark of marks(); track $index) {<i [class]="'cell ' + mark"></i>}`,
  host: { 'aria-hidden': 'true' },
})
export class ClassWall {
  protected readonly marks = signal(firstPicture());

  constructor() {
    if (window.matchMedia?.('(prefers-reduced-motion: reduce)').matches) {
      return;
    }
    const timer = setInterval(() => this.solveOne(), STEP_MS);
    inject(DestroyRef).onDestroy(() => clearInterval(timer));
  }

  private solveOne(): void {
    this.marks.update((marks) => {
      const working = marks.flatMap((mark, i) => (mark === 'tried now' ? [i] : []));
      if (!working.length) {
        return firstPicture();
      }
      const at = working[Math.floor(Math.random() * working.length)];
      return marks.map((mark, i) => (i === at ? 'solved' : i === at + 1 && i % COLUMNS ? 'tried now' : mark));
    });
  }
}

function firstPicture(): Mark[] {
  let seed = 11;
  const random = () => (seed = (seed * 16807) % 2147483647) / 2147483647;
  return Array.from({ length: ROWS }, () => {
    const reached = 3 + Math.floor(random() * 12);
    return Array.from({ length: COLUMNS }, (_, i): Mark =>
      i < reached ? (random() < 0.1 ? 'tried' : random() < 0.1 ? 'some' : 'solved') : i === reached ? 'tried now' : '');
  }).flat();
}

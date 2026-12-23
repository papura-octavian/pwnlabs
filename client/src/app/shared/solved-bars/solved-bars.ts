import { Component, computed, input } from '@angular/core';
import { count } from '../cells';

// How many students solved each room of a session, one bar for each room.
@Component({
  selector: 'app-solved-bars',
  styles: `
    :host { display: flex; gap: 2px; align-items: flex-end; height: var(--height, 26px); }
    i { flex: 0 1 28px; min-width: 0; height: 100%; display: flex; align-items: flex-end; background: var(--raised); }
    b { width: 100%; background: var(--success); transition: height 0.5s; }
  `,
  template: `@for (share of shares(); track $index) {<i><b [style.height.%]="share"></b></i>}`,
  host: { role: 'img', '[attr.aria-label]': 'label()' },
})
export class SolvedBars {
  readonly solved = input.required<number[]>();
  readonly students = input.required<number>();

  protected readonly shares = computed(() => this.solved().map((n) => (this.students() ? Math.min(100, (100 * n) / this.students()) : 0)));
  protected readonly label = computed(() => {
    const everyone = this.solved().filter((n) => n > 0 && n >= this.students()).length;
    return `${count(this.solved().filter((n) => n > 0).length, 'room')} of ${this.solved().length} solved by somebody, ${everyone} by everyone`;
  });
}

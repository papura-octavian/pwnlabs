import { Component, computed, input } from '@angular/core';
import { LEVELS, levelName } from '../room-filter/room-catalog';

// How hard a room is: one to four small red bars and the word, the same as on the website of the store.
@Component({
  selector: 'app-level',
  styles: `
    :host { display: inline-flex; gap: 8px; align-items: baseline; margin-right: 12px; white-space: nowrap; }
    span { display: inline-flex; gap: 2px; }
    i { width: 5px; height: 12px; border-radius: 1px; background: var(--border); }
    .on { background: var(--accent); }
  `,
  template: `<span aria-hidden="true">@for (on of steps(); track $index) {<i [class.on]="on"></i>}</span>{{ name() }}`,
})
export class Level {
  readonly of = input.required<string>();
  protected readonly steps = computed(() => LEVELS.map((_, i) => i <= LEVELS.indexOf(this.of())));
  protected readonly name = computed(() => levelName(this.of()));
}

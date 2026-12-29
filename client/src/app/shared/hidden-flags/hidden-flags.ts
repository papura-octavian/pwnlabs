import { Component, computed, input } from '@angular/core';
import { flagCells } from '../cells';

// The flags of a room that hides them: one block for each, and nothing about what they are.
@Component({
  selector: 'app-hidden-flags',
  styles: `
    :host { display: flex; flex-wrap: wrap; gap: 8px; margin-top: 16px; }
    .cell { width: 22px; height: 34px; border-radius: 3px; transition: background-color 0.5s; }
  `,
  template: `@for (css of cells(); track $index) { <i [class]="css"></i> }`,
  host: { role: 'img', '[attr.aria-label]': 'label()' },
})
export class HiddenFlags {
  readonly found = input(0);
  readonly total = input.required<number>();
  protected readonly cells = computed(() => flagCells(this.found(), this.total()));
  protected readonly label = computed(() => `${this.found()} of ${this.total()} flags found`);
}

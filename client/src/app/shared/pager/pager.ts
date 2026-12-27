import { Component, computed, input, model, output } from '@angular/core';
import { count } from '../cells';
import { ALL, SIZES, numbersOf, pageOf } from './pages';

// Over a list: how many rooms are on a page.
@Component({
  selector: 'app-page-size',
  template: `
    <span class="muted" aria-hidden="true">On a page</span>
    <div class="tabs" role="group" aria-label="Rooms on a page">
      @for (choice of sizes; track choice) {
        <button type="button" [attr.aria-pressed]="size() === choice" (click)="size.set(choice)">{{ choice === all ? 'All' : choice }}</button>
      }
    </div>
  `,
  styles: `
    :host { display: flex; flex-wrap: wrap; gap: 0 14px; align-items: center; }
    button { min-width: 28px; }
  `,
})
export class PageSize {
  readonly size = model.required<number>();
  protected readonly sizes = SIZES;
  protected readonly all = ALL;
}

// Under a list: which part of it this is, and the way to the others.
@Component({
  selector: 'app-pager',
  styleUrl: './pager.scss',
  template: `
    <nav aria-label="Pages of rooms">
      <span class="muted" aria-live="polite">{{ text() }}</span>
      @if (at().many > 1) {
        <div>
          <button type="button" class="btn btn-secondary" [disabled]="at().page === 0" (click)="turned.emit(at().page - 1)">Previous</button>
          @for (number of numbers(); track $index) {
            @if (number === null) {
              <span class="gap" aria-hidden="true">...</span>
            } @else {
              <button type="button" class="btn btn-secondary number" [attr.aria-label]="'Page ' + (number + 1)"
                [attr.aria-current]="number === at().page ? 'page' : null" (click)="turned.emit(number)">{{ number + 1 }}</button>
            }
          }
          <button type="button" class="btn btn-secondary" [disabled]="at().page === at().many - 1" (click)="turned.emit(at().page + 1)">Next</button>
        </div>
      }
    </nav>
  `,
})
export class Pager {
  readonly total = input.required<number>();
  readonly size = input.required<number>();
  // Counted from 0.
  readonly page = input.required<number>();
  readonly turned = output<number>();

  protected readonly at = computed(() => pageOf(this.total(), this.size(), this.page()));
  protected readonly numbers = computed(() => numbersOf(this.at().page, this.at().many));
  protected readonly text = computed(() => {
    const { many, from, to } = this.at();
    const all = count(this.total(), 'room');
    return many > 1 ? `${from + 1} to ${to} of ${all}` : all;
  });
}

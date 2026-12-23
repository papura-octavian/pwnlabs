import { Component, ElementRef, afterNextRender, computed, inject, input, output, signal } from '@angular/core';
import { dayAndClock } from './board';

const MINUTE = 60_000;
// The longest change the server takes: one year.
const MAX_MINUTES = 525_600;

// Any number of hours and minutes, added to the time or taken away from it. It says when the session would end.
@Component({
  selector: 'app-time-change',
  styles: `
    :host { display: block; }
    form { display: flex; flex-wrap: wrap; gap: 8px; align-items: center; }
    .field { width: 72px; }
    .cancel { color: var(--muted); padding: 0 12px; }
    p { flex-basis: 100%; }
  `,
  template: `
    <form role="group" aria-label="Change time" (submit)="$event.preventDefault(); plusOff() || changed.emit(minutes())" (keydown.escape)="cancelled.emit()">
      <input class="field" type="number" min="0" [id]="id() + '-hours'" [value]="hours()" (input)="hours.set($any($event.target).value)" />
      <label [for]="id() + '-hours'">hours</label>
      <input class="field" type="number" min="0" [id]="id() + '-minutes'" [value]="rest()" (input)="rest.set($any($event.target).value)" />
      <label [for]="id() + '-minutes'">minutes</label>
      <button type="submit" class="btn btn-primary" [disabled]="busy() || plusOff()">Add</button>
      <button type="button" class="btn btn-secondary" [disabled]="busy() || minusOff()" (click)="changed.emit(-minutes())">Take away</button>
      <button type="button" class="text-btn cancel" (click)="cancelled.emit()">Cancel</button>
      <p class="muted small" aria-live="polite">{{ hint() }}</p>
    </form>
  `,
})
export class TimeChange {
  readonly id = input.required<string>();
  // The student it is for, or nothing for the whole group.
  readonly name = input('');
  readonly endsAt = input.required<number>();
  readonly now = input.required<number>();
  readonly busy = input(false);
  // Minutes, below zero when time is taken away.
  readonly changed = output<number>();
  readonly cancelled = output<void>();

  protected readonly hours = signal('0');
  protected readonly rest = signal('5');
  protected readonly minutes = computed(() => Math.round((Number(this.hours()) || 0) * 60 + (Number(this.rest()) || 0)));
  protected readonly plusOff = computed(() => this.minutes() <= 0 || this.minutes() > MAX_MINUTES);
  protected readonly minusOff = computed(() => this.plusOff() || this.endsAt() - this.minutes() * MINUTE <= this.now() + MINUTE);

  protected readonly hint = computed(() => {
    if (this.plusOff()) {
      return this.minutes() > MAX_MINUTES ? 'That is more than a year.' : 'Type how much time to add or take away.';
    }
    const when = (by: number) => dayAndClock(this.endsAt() + by * MINUTE, this.now());
    return `${this.name() ? `${this.name()} ends` : 'Ends'} at ${when(this.minutes())} if you add it, ` +
      (this.minusOff() ? 'and there is not enough time left to take it away.' : `at ${when(-this.minutes())} if you take it away.`);
  });

  constructor() {
    const element = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
    afterNextRender(() => element.querySelectorAll('input')[1].select());
  }
}

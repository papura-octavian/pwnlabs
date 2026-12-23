import { Component, DestroyRef, computed, inject, input, signal } from '@angular/core';
import { formatClock } from '../lab-panel/time-left';

// "41:12", counting down to a moment. While the session is paused the clock stands still.
@Component({
  selector: 'app-countdown',
  template: `<span class="mono">{{ text() }}</span>`,
})
export class Countdown {
  readonly until = input.required<string>();
  readonly pausedAt = input<string | null>(null);

  private readonly now = signal(Date.now());
  protected readonly text = computed(() => {
    const pausedAt = this.pausedAt();
    return formatClock(Date.parse(this.until()) - (pausedAt ? Date.parse(pausedAt) : this.now())) ?? '0:00';
  });

  constructor() {
    const ticking = setInterval(() => this.now.set(Date.now()), 1000);
    inject(DestroyRef).onDestroy(() => clearInterval(ticking));
  }
}

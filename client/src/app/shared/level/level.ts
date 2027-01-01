import { Component, computed, input } from '@angular/core';
import { LEVELS, levelName } from '../room-filter/room-catalog';

const BARS = LEVELS.filter((level) => level !== 'RedTeam');

// How hard a room is: one to four small red bars and the word. Red Team is above them all and has a red hat with
// glasses instead, red in every theme. The website of the store draws the same.
@Component({
  selector: 'app-level',
  styles: `
    :host { display: inline-flex; gap: 8px; align-items: baseline; margin-right: 12px; white-space: nowrap; }
    span { display: inline-flex; gap: 2px; }
    i { width: 5px; height: 12px; border-radius: 1px; background: var(--border); }
    .on { background: var(--accent); }
    /* The glasses go a little under the line of the text, so a row with a hat is as high as the others. */
    svg { flex: none; align-self: center; margin: -3px 0; color: var(--text); }
    b { color: var(--text); font-weight: 700; letter-spacing: 0.04em; }
  `,
  template: `
    @if (of() === 'RedTeam') {
      <svg viewBox="0 0 24 20" width="24" height="20" aria-hidden="true">
        <path fill="#e8283c" d="M6.3 8.6C6.5 4.4 7.7 1.5 9.7 1.5c1 0 1.5.8 2.3.8s1.3-.8 2.3-.8c2 0 3.2 2.9 3.4 7.1z" />
        <path fill="#8c1020" d="M6.3 6.9h11.4l.2 3H6.1z" />
        <path fill="#e8283c" d="M1 8c2.8 1 6.5 1.3 11 1.3S20.2 9 23 8c.3 2.3-4.6 3.9-11 3.9S.7 10.3 1 8z" />
        <g fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round">
          <circle cx="7.9" cy="16.4" r="2.85" /><circle cx="16.1" cy="16.4" r="2.85" /><path d="M10.8 16c.7-.6 1.7-.6 2.4 0" />
        </g>
      </svg><b>RED TEAM</b>
    } @else {
      <span aria-hidden="true">@for (on of steps(); track $index) {<i [class.on]="on"></i>}</span><ng-container>{{ name() }}</ng-container>
    }
  `,
})
export class Level {
  readonly of = input.required<string>();
  protected readonly steps = computed(() => BARS.map((_, i) => i <= BARS.indexOf(this.of())));
  protected readonly name = computed(() => levelName(this.of()));
}

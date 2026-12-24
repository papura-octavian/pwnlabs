import { Component, signal } from '@angular/core';
import { Mark, lookOf, readBoard } from '../demo';

const KEYS: { mark: Mark; name: string; text: string }[] = [
  { mark: 's', name: 'Solved', text: 'All the flags of the room.' },
  { mark: 'p', name: 'Half full', text: 'Some flags. The more it fills, the more they found.' },
  { mark: 't', name: 'Empty, with a line around it', text: 'Started and left without a flag.' },
  { mark: 'n', name: 'Bright line around it', text: 'They work here now.' },
  { mark: 'x', name: 'Striped', text: 'They sent the flag of a classmate. Press it on the board to see whose it was.' },
  { mark: '.', name: 'Dark', text: 'Not started yet.' },
];

// A small board to try: a press on a meaning leaves only its blocks lit.
@Component({
  selector: 'app-guide-board',
  styleUrl: './guide-board.scss',
  template: `
    <div class="board" aria-hidden="true">
      @for (line of board; track line.name) {
        <strong>{{ line.name }}</strong>
        <span class="cells">
          @for (cell of line.cells; track $index) {
            <i [class]="cell.css" [style.--part]="cell.part" [style.animation-delay]="cell.late" [class.dim]="lit() && lit() !== cell.mark"></i>
          }
        </span>
      }
    </div>
    <h2>Press a block to find it above</h2>
    <div class="keys">
      @for (key of keys; track key.mark) {
        <button type="button" [attr.aria-pressed]="lit() === key.mark" [class.dim]="lit() && lit() !== key.mark" (click)="lit.set(lit() === key.mark ? null : key.mark)">
          <i [class]="key.css" [style.--part]="key.part" aria-hidden="true"></i>
          <span><strong>{{ key.name }}</strong><span class="muted">{{ key.text }}</span></span>
        </button>
      }
    </div>
  `,
})
export class GuideBoard {
  protected readonly lit = signal<Mark | null>(null);
  protected readonly keys = KEYS.map((key) => ({ ...key, ...lookOf(key.mark) }));
  protected readonly board = readBoard(['ssssssn.....', 'sssspsn.....', 'ssssssssn...', 'sstn........', 'sssssn......', 'sspxn.......', 'ssssspn.....', '............'])
    .map((line, i) => ({ name: line.name, cells: line.marks.map((mark, j) => ({ mark, ...lookOf(mark), late: `${(j * 0.07 + (i % 3) * 0.05).toFixed(2)}s` })) }));
}

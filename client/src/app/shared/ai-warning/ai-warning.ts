import { Component, effect, input, output, signal, untracked } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Problem } from '../ai-problem';

// What is wrong with the AI rooms of a session, and a way to look again after the teacher repaired it.
@Component({
  imports: [RouterLink],
  selector: 'app-ai-warning',
  template: `
    <p class="error">{{ problem().title }}</p>
    <p>{{ problem().text }}</p>
    <p class="actions">
      <button type="button" class="text-btn" [disabled]="checking()" (click)="lookAgain()">{{ checking() ? 'Checking...' : 'Check again' }}</button>
      @if (problem().inRooms) {
        <!-- In a tab of its own, so what was chosen on this page stays. -->
        <a class="text-btn" routerLink="/rooms" target="_blank">Change a model in Rooms</a>
      }
      @if (checkedAt(); as time) { <span class="muted small">Checked at {{ time }}</span> }
    </p>
  `,
  styles: `
    :host { display: block; }
    .error { margin-bottom: 4px; font-weight: 600; }
    .actions { display: flex; flex-wrap: wrap; gap: 0 20px; align-items: center; }
  `,
  host: { role: 'status' },
})
export class AiWarning {
  readonly problem = input.required<Problem>();
  readonly checking = input(false);
  readonly again = output<void>();

  // Only after a press: the same warning twice must not look like a button that does nothing.
  protected readonly checkedAt = signal<string | null>(null);
  private asked = false;

  constructor() {
    effect(() => {
      if (!this.checking() && this.asked) {
        this.asked = false;
        untracked(() => this.checkedAt.set(new Date().toLocaleTimeString('en-GB')));
      }
    });
  }

  protected lookAgain(): void {
    this.asked = true;
    this.again.emit();
  }
}

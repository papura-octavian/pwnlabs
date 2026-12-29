import { Component, ElementRef, effect, inject, input, signal } from '@angular/core';
import { catchError, of } from 'rxjs';
import { Lab } from '../../../core/api/lab.model';
import { LabsApi } from '../../../core/api/labs-api';
import { KaliFlag } from './kali-flag';

// Sends flags without leaving Kali: one field for each lab that runs in this session.
@Component({
  imports: [KaliFlag],
  selector: 'app-kali-flags',
  styles: `app-kali-flag + app-kali-flag { margin-top: 16px; padding-top: 16px; border-top: 1px solid var(--border); }`,
  template: `
    @if (labs(); as list) {
      @for (lab of list; track lab.id) {
        <app-kali-flag [lab]="lab" (gone)="remove($event)" />
      } @empty {
        <p>No lab runs now. Start one on the page of its room, then send its flags here.</p>
      }
    } @else {
      <p class="muted">Loading...</p>
    }
  `,
})
export class KaliFlags {
  // Null for a teacher who tries a room.
  readonly sessionId = input.required<string | null>();
  protected readonly labs = signal<Lab[] | null>(null);

  constructor() {
    const element = inject<ElementRef<HTMLElement>>(ElementRef);
    inject(LabsApi).getMine().pipe(catchError(() => of([])))
      .subscribe((labs) => this.labs.set(labs.filter((lab) => (lab.sessionId ?? null) === this.sessionId())));
    // Ready to paste, and the keys no longer go to Kali.
    effect(() => {
      if (this.labs()) {
        setTimeout(() => element.nativeElement.querySelector('input')?.focus());
      }
    });
  }

  protected remove(id: string): void {
    this.labs.update((labs) => labs?.filter((lab) => lab.id !== id) ?? null);
  }
}

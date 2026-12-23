import { Component, computed, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { StudentRoom } from '../../core/api/session.model';
import { cellOf, count } from '../cells';

// All the rooms of a session in one line, each a block that fills with its flags. A press opens the room.
@Component({
  imports: [RouterLink],
  selector: 'app-room-strip',
  styles: `
    :host { display: block; }
    a:hover { filter: brightness(1.25); }
    .cell { transition: background-color 0.3s; }
  `,
  template: `
    <div class="strip" [style.height.px]="height()" (mouseleave)="pointed.emit(null)">
      @for (room of cells(); track room.slug) {
        <!-- The same rooms can be reached with the keyboard from the list of the session. -->
        <a tabindex="-1" [class]="room.cell.css" [style.--part]="room.cell.part" [attr.aria-label]="room.label" [title]="room.label"
          [attr.aria-current]="room.slug === current() ? 'page' : null"
          [routerLink]="['/my-sessions', sessionId(), 'rooms', room.slug]" (mouseenter)="pointed.emit(room.label)"></a>
      }
    </div>
  `,
})
export class RoomStrip {
  readonly sessionId = input.required<string>();
  readonly rooms = input.required<StudentRoom[]>();
  // The room whose lab runs.
  readonly running = input<string | null>(null);
  // The room that is open; it is marked like the running one, because the student works there.
  readonly current = input<string | null>(null);
  readonly height = input(30);
  // The name of the room under the pointer, or null.
  readonly pointed = output<string | null>();

  protected readonly cells = computed(() =>
    this.rooms().map((room, i) => ({
      slug: room.slug,
      cell: cellOf(room.foundFlags, room.totalFlags, room.tried, room.slug === (this.current() ?? this.running())),
      label: `${i + 1}. ${room.title}, ${room.difficulty.toLowerCase()}, ${count(room.points, 'point')}: ` +
        `${room.foundFlags} of ${count(room.totalFlags, 'flag')}`,
    })),
  );
}

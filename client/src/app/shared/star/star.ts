import { Component, computed, inject, input } from '@angular/core';
import { Room } from '../../core/api/room.model';
import { RoomStars } from '../../core/room-stars';
import { Icon } from '../icon/icon';

// Gives a room a star, or takes it. For teachers.
@Component({
  imports: [Icon],
  selector: 'app-star',
  styleUrl: './star.scss',
  template: `
    <button type="button" [class.on]="on()" [attr.aria-pressed]="on()" [attr.aria-label]="'Star ' + room().title"
      [title]="on() ? 'Remove the star' : 'Give it a star'" (click)="stars.toggle(room().slug)">
      <app-icon [name]="on() ? 'star-filled' : 'star'" [size]="size()" />
    </button>
  `,
})
export class Star {
  protected readonly stars = inject(RoomStars);
  readonly room = input.required<Room>();
  readonly size = input(16);
  protected readonly on = computed(() => this.stars.slugs().has(this.room().slug));
}

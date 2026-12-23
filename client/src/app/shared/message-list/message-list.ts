import { Component, computed, input, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { Hint } from '../../core/api/session.model';

// How many messages stand on the page before "Show more".
const SHORT = 3;

// The messages of a session, the newest first. Many of them must not push the rest of the page away.
@Component({
  imports: [DatePipe],
  selector: 'app-message-list',
  styleUrl: './message-list.scss',
  templateUrl: './message-list.html',
})
export class MessageList {
  readonly messages = input.required<Hint[]>();

  protected readonly open = signal(false);
  protected readonly hidden = computed(() => Math.max(0, this.messages().length - SHORT));
  protected readonly shown = computed(() => (this.open() ? this.messages() : this.messages().slice(0, SHORT)));
}

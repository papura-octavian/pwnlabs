import { Component, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TeacherMessage } from '../../core/api/session.model';
import { LiveSessions } from '../../core/live/live-sessions';
import { MESSAGE_MS, MessageAlert } from '../../core/live/message-alert';
import { Icon } from '../icon/icon';

// A message from the teacher, for five seconds in the corner of any page, Kali included.
// It stays on the page of the session, so nothing is lost when it goes away.
@Component({
  imports: [Icon],
  selector: 'app-teacher-messages',
  styleUrl: './teacher-messages.scss',
  templateUrl: './teacher-messages.html',
  host: { role: 'status' },
})
export class TeacherMessages {
  private readonly alert = inject(MessageAlert);
  protected readonly shown = signal<TeacherMessage[]>([]);

  constructor() {
    inject(LiveSessions).messages.pipe(takeUntilDestroyed()).subscribe((message) => {
      this.shown.update((messages) => [...messages, message]);
      setTimeout(() => this.dismiss(message), MESSAGE_MS);
      this.alert.announce(message);
    });
  }

  protected dismiss(message: TeacherMessage): void {
    this.shown.update((messages) => messages.filter((m) => m !== message));
  }
}

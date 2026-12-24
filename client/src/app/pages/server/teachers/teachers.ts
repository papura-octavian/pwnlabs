import { Component, inject, output, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { Observable } from 'rxjs';
import { ServerApi } from '../../../core/api/server-api';
import { NewInvitation, TeacherAccount, TeacherAccounts } from '../../../core/api/server.model';

const DAY = new Intl.DateTimeFormat('en-GB', { day: 'numeric', month: 'long' });

// The accounts of the teachers, for the owner: who may join and who may still sign in. Nothing about their classes.
@Component({
  selector: 'app-teachers',
  styleUrl: './teachers.scss',
  templateUrl: './teachers.html',
})
export class Teachers {
  private readonly api = inject(ServerApi);

  readonly ownerChanged = output<void>();

  protected readonly accounts = signal<TeacherAccounts | null>(null);
  protected readonly error = signal('');
  protected readonly busy = signal(false);

  protected readonly inviting = signal(false);
  protected readonly made = signal<NewInvitation | null>(null);
  protected readonly copied = signal(false);

  // The row that is open, and the question in it.
  protected readonly open = signal<string | null>(null);
  protected readonly asked = signal<'close' | 'make-owner' | null>(null);

  constructor() {
    this.load();
  }

  protected linkOf(invitation: NewInvitation): string {
    return `${location.origin}/invite/${invitation.token}`;
  }

  protected day(at: string): string {
    return DAY.format(new Date(at));
  }

  protected stateOf(teacher: TeacherAccount): string {
    if (teacher.isOwner) {
      return 'Owner, you';
    }
    if (teacher.isClosed) {
      return 'Account closed';
    }
    if (!teacher.lastLoginAt) {
      return 'Has not logged in yet';
    }
    return new Date(teacher.lastLoginAt).toDateString() === new Date().toDateString() ? 'Logged in today' : `Last login on ${this.day(teacher.lastLoginAt)}`;
  }

  protected flipInvite(name: HTMLInputElement): void {
    this.inviting.update((on) => !on);
    this.made.set(null);
    name.value = '';
    if (this.inviting()) {
      // The part is still hidden now, and a hidden field cannot get the focus.
      setTimeout(() => name.focus());
    }
  }

  protected invite(event: Event, name: HTMLInputElement): void {
    event.preventDefault();
    if (!name.value.trim()) {
      name.focus();
      return;
    }
    this.run(this.api.invite(name.value.trim()), (made) => {
      this.copied.set(false);
      this.made.set(made);
      this.load();
    });
  }

  protected copy(link: string): void {
    navigator.clipboard?.writeText(link).then(() => this.copied.set(true));
  }

  protected cancel(id: string): void {
    this.run(this.api.cancelInvitation(id), () => {
      this.made.update((made) => (made?.id === id ? null : made));
      this.load();
    });
  }

  protected flip(id: string): void {
    this.asked.set(null);
    this.open.update((open) => (open === id ? null : id));
  }

  protected change(teacher: TeacherAccount, action: 'close' | 'open' | 'make-owner'): void {
    this.run(this.api.changeTeacher(teacher.id, action), () => {
      this.open.set(null);
      this.asked.set(null);
      if (action === 'make-owner') {
        this.ownerChanged.emit();
      } else {
        this.load();
      }
    });
  }

  private load(): void {
    this.api.getTeachers().subscribe({
      next: (accounts) => this.accounts.set(accounts),
      error: () => this.error.set('The teachers could not be loaded. Reload the page to try again.'),
    });
  }

  private run<T>(request: Observable<T>, done: (answer: T) => void): void {
    this.busy.set(true);
    this.error.set('');
    request.subscribe({
      next: (answer) => {
        this.busy.set(false);
        done(answer);
      },
      error: (response: HttpErrorResponse) => {
        this.busy.set(false);
        this.error.set(response.error?.detail ?? 'It did not work. Try again.');
      },
    });
  }
}

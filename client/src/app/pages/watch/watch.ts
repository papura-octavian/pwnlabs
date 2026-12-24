import { Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { interval } from 'rxjs';
import { SessionsApi } from '../../core/api/sessions-api';
import { LiveSessions } from '../../core/live/live-sessions';
import { Screen } from '../../shared/screen/screen';
import { readStudents, statusOf } from '../session-board/board';

// The screen of one student, for the teacher, in a tab of its own. The names of the others with Kali go from one to another.
@Component({
  imports: [RouterLink, Screen],
  selector: 'app-watch',
  styleUrl: './watch.scss',
  template: `
    <header>
      <h1>{{ student()?.name }}</h1>
      <p class="muted">{{ note() }}</p>
      <nav aria-label="Students with Kali open">
        @for (other of withKali(); track other.id) {
          <a [routerLink]="['/sessions', sessionId, 'watch', other.id]" [attr.aria-current]="other.id === studentId ? 'page' : null">{{ other.name }}</a>
        }
      </nav>
      <p class="muted small">You only watch. The student is told, and it is written in their log.</p>
    </header>
    @if (student(); as student) {
      @if (student.state?.hasScreen) {
        <app-screen [path]="path" [viewOnly]="true" />
      } @else {
        <div class="off">
          <h2 role="status">{{ student.name }} does not have Kali open</h2>
          <p class="muted">The screen comes here by itself when Kali is open.</p>
        </div>
      }
    } @else if (board()) {
      <p class="error">This student is not in the session.</p>
    }
  `,
})
export class Watch {
  private readonly params = inject(ActivatedRoute).snapshot.paramMap;
  protected readonly sessionId = this.params.get('id')!;
  protected readonly studentId = this.params.get('studentId')!;
  protected readonly path = `/api/v1/screens/${this.sessionId}/${this.studentId}`;
  private readonly sessionsApi = inject(SessionsApi);
  protected readonly board = toSignal(inject(LiveSessions).watch(() => this.sessionsApi.getBoard(this.sessionId), this.sessionId));

  private readonly now = signal(Date.now());
  private readonly students = computed(() => (this.board() ? readStudents(this.board()!) : []));
  protected readonly student = computed(() => this.students().find((student) => student.id === this.studentId));
  protected readonly withKali = computed(() => this.students().filter((s) => s.state?.hasScreen).sort((a, b) => a.name.localeCompare(b.name)));
  protected readonly note = computed(() => (this.student() ? statusOf(this.student()!, this.board()!, this.now()).note : ''));

  constructor() {
    interval(1000).pipe(takeUntilDestroyed()).subscribe(() => this.now.set(Date.now()));
  }
}

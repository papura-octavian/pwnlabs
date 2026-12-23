import { Component, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { SessionsApi } from '../../core/api/sessions-api';
import { Screen } from '../../shared/screen/screen';

// The screen of one student, for the teacher.
@Component({
  imports: [RouterLink, Screen],
  selector: 'app-watch',
  styleUrl: '../kali/kali.scss',
  template: `
    <header>
      <a class="back" [routerLink]="['/sessions', sessionId]">{{ board()?.session?.name ?? 'Session' }}</a>
      <h1>{{ name() }}</h1>
    </header>
    <p class="targets muted">You only see the screen. The student is told that you are watching, and it is written in their log.</p>
    <div class="area"><app-screen [path]="path" [viewOnly]="true" /></div>
  `,
})
export class Watch {
  private readonly params = inject(ActivatedRoute).snapshot.paramMap;
  protected readonly sessionId = this.params.get('id')!;
  private readonly studentId = this.params.get('studentId')!;
  protected readonly path = `/api/v1/screens/${this.sessionId}/${this.studentId}`;
  protected readonly board = toSignal(inject(SessionsApi).getBoard(this.sessionId));
  protected readonly name = computed(() => this.board()?.rows.find((row) => row.studentId === this.studentId)?.name ?? '');
}

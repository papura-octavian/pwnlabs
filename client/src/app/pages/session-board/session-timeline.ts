import { Component, DestroyRef, computed, inject, input, output, signal } from '@angular/core';
import { DatePipe, NgTemplateOutlet } from '@angular/common';
import { RouterLink } from '@angular/router';
import { BoardRow, SessionBoard, StudentState } from '../../core/api/session.model';
import { Countdown } from '../../shared/countdown/countdown';
import { Axis, axisOf, legend, marks, position, ticks } from './timeline';

const DAY = 24 * 60 * 60_000;

interface Note {
  text: string;
  tone: 'muted' | 'good' | 'warning' | 'danger';
  // The text ends with a countdown to this moment.
  until?: string;
}

// The lesson as a timeline: a line per student, with each flag at the minute it was found.
@Component({
  imports: [DatePipe, NgTemplateOutlet, RouterLink, Countdown],
  selector: 'app-session-timeline',
  styleUrl: './session-timeline.scss',
  templateUrl: './session-timeline.html',
})
export class SessionTimeline {
  readonly board = input.required<SessionBoard>();
  readonly busy = input(false);
  readonly selectedId = input<string | null>(null);

  // Five more minutes: for one student, or for the group when there is none.
  readonly extend = output<string | undefined>();
  readonly toggleLog = output<BoardRow>();

  private readonly clock = signal(Date.now());

  protected readonly running = computed(() => ['Open', 'Paused'].includes(this.board().session.status));
  protected readonly axis = computed<Axis>(() => axisOf(this.board()) ?? { start: 0, end: 1 });
  protected readonly ticks = computed(() => ticks(this.axis()));
  // Past one day, the hour alone does not say which day it is.
  protected readonly tickFormat = computed(() => (this.axis().end - this.axis().start > DAY ? 'd MMM, HH:mm' : 'HH:mm'));
  protected readonly legend = computed(() => legend(this.board().rooms));
  protected readonly many = computed(() => this.board().rooms.length > 6);

  // Where the line of the current moment stands, in percent. It does not move during a pause.
  protected readonly now = computed(() => {
    const { closedAt, pausedAt } = this.board();
    const stopped = closedAt ?? pausedAt;
    return position(this.axis(), stopped ? Date.parse(stopped) : this.clock());
  });

  // In the first half of the lesson, what a student does now fits after the line. Later it goes under the name.
  protected readonly late = computed(() => !this.running() || this.now() > 55);

  protected readonly lines = computed(() => {
    const board = this.board();
    const states = new Map(board.students.map((s) => [s.studentId, s]));
    return board.rows.map((row) => {
      const state = states.get(row.studentId)!;
      const found = marks(this.axis(), state.found, this.legend());
      return {
        row,
        state,
        start: state.startedAt ? position(this.axis(), Date.parse(state.startedAt)) : null,
        marks: found,
        // Early in a long session the flags reach past the current moment; the notes start after them.
        notesFrom: Math.max(this.now(), found.at(-1)?.left ?? 0),
        notes: this.notes(state),
      };
    });
  });

  constructor() {
    const ticking = setInterval(() => this.clock.set(Date.now()), 5000);
    inject(DestroyRef).onDestroy(() => clearInterval(ticking));
  }

  private notes(state: StudentState): Note[] {
    const notes: Note[] = [];
    if (this.running()) {
      if (state.runningRoom) {
        notes.push({ text: state.runningRoom, tone: 'muted' });
      } else {
        const text = state.startedAt ? 'No lab' : 'Has not started a lab';
        notes.push({ text, tone: state.isIdle && !state.startedAt ? 'warning' : 'muted' });
      }
      if (state.labStopsAt) {
        notes.push({ text: 'Lab stops in', tone: 'good', until: state.labStopsAt });
      } else if (state.isIdle && state.startedAt) {
        notes.push({ text: `Nothing since ${clockTime(state.lastActivityAt!)}`, tone: 'warning' });
      }
    }
    if (state.flagsFrom.length) {
      notes.push({ text: `Sent a flag from ${state.flagsFrom.join(', ')}`, tone: 'danger' });
    }
    if (state.extraMinutes) {
      notes.push({ text: `+${state.extraMinutes} min`, tone: 'muted' });
    }
    return notes;
  }
}

function clockTime(at: string): string {
  return new Date(at).toLocaleTimeString('en-GB', { hour: '2-digit', minute: '2-digit' });
}

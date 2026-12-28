import { Component, computed, input, output, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ServerCheck } from '../../../core/api/session.model';
import { aiProblem } from '../../../shared/ai-problem';
import { AiWarning } from '../../../shared/ai-warning/ai-warning';
import { AnswersEach, answers } from '../../../shared/answers-each/answers-each';
import { count } from '../../../shared/cells';
import { megabytes } from '../../../shared/room-memory';
import { Seats } from '../../../shared/seats/seats';
import { dayAndClock } from '../board';

// Before the lesson: does this class fit on the server now, next to the others? It warns, and never stops anybody.
@Component({
  imports: [AiWarning, AnswersEach, RouterLink, Seats],
  selector: 'app-server-ready',
  styleUrl: './server-ready.scss',
  templateUrl: './server-ready.html',
})
export class ServerReady {
  readonly check = input.required<ServerCheck | null>();
  readonly groupId = input.required<string>();
  // Some rooms of the session cannot be solved with a browser.
  readonly needsKali = input(false);
  readonly busy = input(false);
  readonly checking = input(false);
  readonly checkAgain = output<void>();
  readonly opened = output<void>();
  readonly desktopChanged = output<boolean>();
  readonly answersChanged = output<number>();

  protected readonly answers = answers;

  protected readonly megabytes = megabytes;
  // Turned off here, so it can be turned on again here.
  protected readonly turnedOff = signal(false);
  protected readonly all = computed(() => this.check()!.fits >= this.check()!.studentCount);
  protected readonly ai = computed(() => aiProblem(this.check()?.ai));
  protected readonly calm = computed(() => {
    const check = this.check();
    return !check || (check.studentCount > 0 && this.all() && !check.missingRooms.length && !this.ai());
  });

  protected readonly verdict = computed(() => {
    const { studentCount: students, fits, others } = this.check()!;
    if (this.all()) {
      return students === 1 ? 'The student fits' : `All ${students} students fit`;
    }
    return `${fits} of ${count(students, 'student')} ${fits === 1 ? 'fits' : 'fit'}${others?.fitsAfter ? ' now' : ''}`;
  });
  protected readonly why = computed(() => {
    const { studentCount: students, others, limit, limitCount, neededMb, memoryMb } = this.check()!;
    const one = others?.count === 1;
    const who = one ? 'Another class is' : `${others?.count} other classes are`;
    if (this.all()) {
      const { rooms } = this.check()!.worst;
      const alone = rooms.length < 2 ? 'No other class is using the server.'
        : `Also when every student keeps ${rooms.length} labs${this.check()!.hasDesktop ? ' and Kali' : ''} open the whole lesson.`;
      return others ? `${who} using the server too, and there is room for ${one ? 'both' : 'all'}.` : alone;
    }
    if (others?.fitsAfter) {
      const when = dayAndClock(Date.parse(others.fitsAfter), Date.now());
      const everybody = students === 1 ? 'the student fits' : `all ${students} fit`;
      return one ? `${who} using the server until about ${when}. After that, ${everybody}.` : `${who} using the server. After about ${when}, ${everybody}.`;
    }
    const reason = limit === 'Memory'
      ? `They need about ${megabytes(neededMb)}, and the labs of this server may use ${megabytes(memoryMb)}.`
      : `This server runs at most ${limit === 'Labs' ? count(limitCount, 'lab') : `${limitCount} Kali`} at the same time.`;
    return others ? `${reason} ${who} using a part of it.` : reason;
  });

  // The memory as a bar: the other classes, then this one, as much of it as has a place.
  protected readonly bar = computed(() => {
    const { neededMb, memoryMb, others } = this.check()!;
    const taken = Math.min(others?.neededMb ?? 0, memoryMb);
    const free = memoryMb - taken;
    const share = (mb: number) => `${(100 * mb) / Math.max(1, memoryMb)}%`;
    return { others: share(taken), mine: share(Math.min(neededMb, free)), over: neededMb > free, free };
  });

  // What the memory is for, when every student keeps everything open.
  protected readonly worst = computed(() => {
    const { studentCount: students, hasDesktop, neededMb, worst } = this.check()!;
    const who = students === 1 ? '1 student with' : `${students} students, each with`;
    const rooms = worst.rooms.length === 1 ? 'the heaviest room open' : `the ${worst.rooms.length} heaviest rooms open`;
    return [
      { what: 'Labs', how: worst.rooms.length ? `${who} ${rooms}: ${worst.rooms.join(', ')}` : '', mb: worst.labsMb },
      ...(hasDesktop ? [{ what: 'Kali', how: `${who} one desktop`, mb: worst.desktopsMb }, { what: 'Together', how: '', mb: neededMb }] : []),
    ];
  });

  protected setDesktop(on: boolean): void {
    this.turnedOff.set(!on);
    this.desktopChanged.emit(on);
  }
}

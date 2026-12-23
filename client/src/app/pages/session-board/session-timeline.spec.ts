import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { SessionBoard, StudentState } from '../../core/api/session.model';
import { SessionTimeline } from './session-timeline';

const ago = (minutes: number) => new Date(Date.now() - minutes * 60_000).toISOString();

// A lesson of 50 minutes that has been open for some of them.
function boardAfter(minutes: number, student: Partial<StudentState> = {}, status = 'Open'): SessionBoard {
  return {
    session: { id: 's1', name: 'WEB', status, openedAt: ago(minutes), endsAt: ago(minutes - 50) },
    pausedAt: null,
    closedAt: status === 'Closed' ? ago(0) : null,
    rooms: [{ slug: 'sally', title: 'Sally', points: 40, flags: ['Old history', 'Members only'] }],
    rows: [{ studentId: 'ana', name: 'Pop Ana', points: 20, found: [1] }],
    students: [{
      studentId: 'ana', runningRoom: 'Sally', lastActivityAt: ago(1), isIdle: false, wrongFlags: 0, flagsFrom: [], extraMinutes: 0,
      startedAt: ago(minutes - 1), found: [{ room: 0, flag: 0, at: ago(minutes - 5) }], labStopsAt: null, hasScreen: false, ...student,
    }],
    hints: [],
  } as unknown as SessionBoard;
}

describe('SessionTimeline', () => {
  let fixture: ComponentFixture<SessionTimeline>;
  let page: HTMLElement;

  async function show(board: SessionBoard) {
    TestBed.configureTestingModule({ imports: [SessionTimeline], providers: [provideRouter([])] });
    fixture = TestBed.createComponent(SessionTimeline);
    fixture.componentRef.setInput('board', board);
    page = fixture.nativeElement;
    await fixture.whenStable();
  }

  const text = (selector: string) => page.querySelector(selector)?.textContent?.replace(/\s+/g, ' ').trim();

  it('shows a flag at the minute it was found', async () => {
    await show(boardAfter(20));
    const mark = page.querySelector<HTMLElement>('li .mark')!;

    expect(mark.textContent).toBe('1');
    expect(mark.getAttribute('aria-label')).toContain('Found Old history at');
    expect(parseFloat(mark.style.left)).toBeCloseTo(10, 1);
  });

  it('tells what the student does after the line, and under the name late in the lesson', async () => {
    await show(boardAfter(10));
    expect(text('.track .notes')).toBe('Sally');
    TestBed.resetTestingModule();

    await show(boardAfter(40));
    expect(page.querySelector('.track .notes')).toBeNull();
    expect(text('.name .notes')).toBe('Sally');
  });

  it('starts what the student does after the last flag, also when the flags pass the current moment', async () => {
    const board = boardAfter(2);
    board.rooms[0].flags = ['a', 'b', 'c', 'd', 'e'];
    board.students[0].found = [0, 1, 2, 3, 4].map((flag) => ({ room: 0, flag, at: ago(1) }));
    await show(board);

    const lefts = [...page.querySelectorAll<HTMLElement>('li .mark')].map((mark) => parseFloat(mark.style.left));
    const from = parseFloat(page.querySelector<HTMLElement>('.track .notes')!.style.getPropertyValue('--from'));
    expect(Math.max(...lefts)).toBeGreaterThan(10);
    expect(from).toBe(Math.max(...lefts));
  });

  it('points at a copied flag and at a student who has not started', async () => {
    await show(boardAfter(20, { runningRoom: null, startedAt: null, found: [], isIdle: true, flagsFrom: ['Rus Dan'] }));

    expect(text('.notes .warning')).toBe('Has not started a lab');
    expect(text('.notes .danger')).toBe('Sent a flag from Rus Dan');
    expect(page.querySelector('.work')).toBeNull();
  });

  it('asks for minutes for one student or for the group', async () => {
    await show(boardAfter(20));
    const asked: (string | undefined)[] = [];
    fixture.componentInstance.extend.subscribe((id) => asked.push(id));

    page.querySelector<HTMLButtonElement>('.head button')!.click();
    page.querySelector<HTMLButtonElement>('li .actions button')!.click();

    expect(asked).toEqual([undefined, 'ana']);
  });

  it('folds the list of flags when there are many rooms', async () => {
    await show(boardAfter(20));
    expect(page.querySelector('details')!.open).toBe(true);
    TestBed.resetTestingModule();

    const board = boardAfter(20);
    board.rooms = Array.from({ length: 52 }, (_, i) => ({ ...board.rooms[0], slug: `r${i}` }));
    await show(board);
    expect(page.querySelector('details')!.open).toBe(false);
    expect(text('summary')).toBe('The 52 rooms and their flags');
  });

  it('a closed session keeps the flags, without the time and the extra minutes', async () => {
    await show(boardAfter(30, {}, 'Closed'));

    expect(page.querySelectorAll('li .mark').length).toBe(1);
    expect(page.querySelector('.clock')).toBeNull();
    expect(page.querySelector('.now')).toBeNull();
    expect(text('li .actions')).toBe('Log');
  });
});

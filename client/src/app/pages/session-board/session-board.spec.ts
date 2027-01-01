import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { SessionsApi } from '../../core/api/sessions-api';
import { LiveSessions } from '../../core/live/live-sessions';
import { SessionBoard } from './session-board';

const from = (minutes: number) => new Date(Date.now() + minutes * 60_000).toISOString();
const student = (id: string, visits: unknown[] = [], found: unknown[] = []) => ({
  studentId: id, runningRoom: null, lastActivityAt: null, isIdle: false, wrongFlags: 0, flagsFrom: [], extraMinutes: 0, startedAt: null,
  found, labStopsAt: null, hasScreen: false, visits, otherDevicesAt: [], labs: [] as object[],
});

function board(status = 'Open') {
  return {
    session: {
      id: 's', name: 'Lesson', groupId: 'g', groupName: '12B', status, isExam: false, durationMinutes: 90, roomCount: 2, studentCount: 2,
      openedAt: status === 'Draft' ? null : from(-30), endsAt: status === 'Draft' ? null : from(60), closedAt: null, solved: [1, 0],
    },
    pausedAt: null, closedAt: null, hints: [], labExtendMinutes: 60,
    rooms: [
      { slug: 'a', title: 'Alpha', difficulty: 'Easy', points: 20, needsKali: false, flags: ['One'] },
      { slug: 'b', title: 'Beta', difficulty: 'Medium', points: 40, needsKali: true, flags: ['One', 'Two'] },
    ],
    rows: [{ studentId: 'ana', name: 'Ana', points: 20, found: [1, 0] }, { studentId: 'radu', name: 'Radu', points: 0, found: [0, 0] }],
    students: [
      student('ana', [
        { room: 0, startedAt: from(-29), endedAt: from(-20), wrongAt: [from(-25)], copied: [] },
        { room: 1, startedAt: from(-3), endedAt: null, wrongAt: [], copied: [] },
      ], [{ room: 0, flag: 0, at: from(-21) }]),
      student('radu'),
    ],
  };
}

describe('SessionBoard', () => {
  let fixture: ComponentFixture<SessionBoard>;
  let page: HTMLElement;
  const api = {
    getBoard: vi.fn(), getLog: vi.fn(() => of([])), extend: vi.fn(() => of(undefined)), extendLabs: vi.fn(() => of(undefined)), change: vi.fn(() => of(undefined)),
    delete: vi.fn(() => of(undefined)), checkServer: vi.fn((): unknown => of(null)),
    setDesktop: vi.fn(() => of(undefined)), setAiAnswers: vi.fn(() => of(undefined)),
  };

  async function open(data = board(), check: object | null = null) {
    vi.clearAllMocks();
    api.getBoard.mockReturnValue(of(data));
    if (check) {
      api.checkServer.mockReturnValue(of(check));
    }
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: SessionsApi, useValue: api },
        { provide: LiveSessions, useValue: { watch: (load: () => unknown) => load() } },
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ id: 's' }) } } },
      ],
    });
    fixture = TestBed.createComponent(SessionBoard);
    page = fixture.nativeElement;
    await fixture.whenStable();
  }

  const button = (text: string, inside: Element = page) =>
    [...inside.querySelectorAll('button')].find((b) => b.textContent!.trim() === text)!;
  const press = async (element: HTMLElement) => {
    element.click();
    await fixture.whenStable();
  };
  const type = async (selector: string, value: string) => {
    const input = page.querySelector<HTMLInputElement>(selector)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    await fixture.whenStable();
  };

  it('adds or takes away exactly the time that was typed', async () => {
    await open();
    await press(button('Change time'));
    await type('#group-hours', '1');
    await type('#group-minutes', '17');
    expect(button('Take away').disabled).toBe(true);
    expect(page.textContent).toContain('there is not enough time left to take it away');
    await press(button('Add'));
    expect(api.extend).toHaveBeenLastCalledWith('s', 77);
    expect(page.querySelector('.fold.open')).toBeNull();
    await vi.waitFor(() => expect(page.querySelector('app-time-change')).toBeNull());

    await press(button('Change time'));
    await type('#group-minutes', '23');
    await press(button('Take away'));
    expect(api.extend).toHaveBeenLastCalledWith('s', -23);
  });

  const lab = (id: string, minutes: number, more = {}) => ({ id, room: 1, stopsAt: from(minutes), canGetMinutes: 60, stopsEarly: false, ...more });

  it('gives an hour to all the labs at work, or to one', async () => {
    const data = board();
    data.students[0].labs = [lab('l1', 20)];
    data.students[1].labs = [lab('l2', 10), lab('l3', 3, { stopsEarly: true })];
    await open(data);

    expect(page.textContent).toMatch(/2 labs run now\. The first one stops at \d\d:\d\d, for Radu\./);
    await press(button('Add 1 hour to all'));
    expect(api.extendLabs).toHaveBeenLastCalledWith('s', null);

    await press(page.querySelector<HTMLElement>('.who button')!);
    const panel = page.querySelector('app-board-panel')!;
    expect(panel.querySelector('.lab')!.textContent).toMatch(/Beta stops at \d\d:\d\d\./);
    await press(button('Add 1 hour', panel));
    expect(api.extendLabs).toHaveBeenLastCalledWith('s', 'l1');
  });

  it('says that labs run until the session ends, in place of a button that gives nothing', async () => {
    const data = board();
    data.students[0].labs = [lab('l1', 60, { canGetMinutes: 0 })];
    await open(data);

    expect(page.textContent).toContain('They run until the session ends. Change time gives more.');
    expect(button('Add 1 hour')).toBeUndefined();
    await press(page.querySelector<HTMLElement>('.who button')!);
    expect(page.querySelector('app-board-panel .lab')!.textContent).toContain('with the session. Change time gives more.');
  });

  it('gives more AI answers while the session runs', async () => {
    const key = { works: true, models: ['small'], rooms: ['Beta'], answersEach: 100 };
    await open(board(), { ai: { hasOllama: true, models: [], neededMb: 0, cardMb: null, key } });
    expect(page.querySelector('app-answers-each output')!.textContent).toBe('100');
    api.checkServer.mockReturnValue(of({ ai: { hasOllama: true, models: [], neededMb: 0, cardMb: null, key: { ...key, answersEach: 120 } } }));
    await press(page.querySelector<HTMLElement>('[aria-label="20 answers more"]')!);
    expect(api.setAiAnswers).toHaveBeenCalledWith('s', 120);
    expect(page.querySelector('app-answers-each output')!.textContent).toBe('120');
  });

  it('changes the time of one student from the panel of that student', async () => {
    await open();
    await press(page.querySelector<HTMLElement>('.who button')!);
    const panel = page.querySelector('app-board-panel')!;
    expect(panel.querySelector('h2')?.textContent).toBe('Ana');
    expect(panel.textContent).toContain('1 of 2 rooms, 20 points. 12 min in labs, 1 wrong flag.');
    expect([...panel.querySelectorAll('.item strong')].map((s) => s.textContent)).toEqual(['Beta', 'Alpha']);
    expect(panel.querySelector('.break')?.textContent).toBe('Break of 17 min');

    await press(button('Change time', panel));
    await type('#student-minutes', '12');
    await press(button('Add', panel));
    expect(api.extend).toHaveBeenLastCalledWith('s', 12, 'ana');
    expect(panel.querySelector('.fold.open')).toBeNull();
  });

  it('opens the room that was pressed in the line of a student, and a room from its bar', async () => {
    await open();
    await press(page.querySelector<HTMLElement>('.line .cell[data-room="0"]')!);
    expect(page.querySelector('.item .fold.open')?.textContent).toContain('Found One');
    expect(page.querySelector('.item.lit strong')?.textContent).toBe('Alpha');

    await press(page.querySelector<HTMLElement>('.bars button')!);
    const panel = page.querySelector('app-board-panel')!;
    expect(panel.textContent).toContain('Room 1, easy, 20 points. Solved by 1 of 2.');
    expect(panel.textContent).toContain('Not tried by Radu.');
  });

  it('has a bar for every room, also for one that nobody tried, and marks only the open room', async () => {
    const data = board();
    data.students = [student('ana'), student('radu', [{ room: 1, startedAt: from(-3), endedAt: null, wrongAt: [], copied: [] }])];
    await open(data);
    const bars = [...page.querySelectorAll<HTMLElement>('.bars button')];
    const tried = bars.map((bar) => bar.querySelector<HTMLElement>('.track .tried')!.style.height);
    expect(tried).toEqual(['0%', '50%']);

    await press(bars[1]);
    expect(bars.map((bar) => bar.getAttribute('aria-current'))).toEqual([null, 'true']);
  });

  it('shows who needs a look, and asks before it closes the session', async () => {
    await open();
    expect([...page.querySelectorAll('.alert strong')].map((a) => a.textContent)).toEqual(['Radu']);

    await press(button('Close session'));
    expect(api.change).not.toHaveBeenCalled();
    await press(button('Keep it open'));
    await press(button('Close session'));
    await press(button('Close session', page.querySelector('.fold.open')!));
    expect(api.change).toHaveBeenCalledWith('s', 'close');
  });

  it('says before the lesson if the class fits, and turns Kali off', async () => {
    api.checkServer.mockReturnValue(of({
      studentCount: 14, hasDesktop: true, fits: 10, neededMb: 9000, memoryMb: 8192, limit: 'Memory', limitCount: 0, fitsWithoutKali: true, worst: { rooms: ['Room'], labsMb: 1, desktopsMb: 1 }, others: null,
      missingRooms: [], ai: null,
    }));
    await open(board('Draft'));
    expect(page.querySelector('.verdict')!.textContent).toBe('10 of 14 students fit');
    expect(page.textContent).toContain('Every student gets a Kali desktop');
    expect(page.querySelector('app-board-lines')).toBeNull();

    const button = (text: string) => [...page.querySelectorAll('button')].find((b) => b.textContent!.trim() === text)!;
    button('Turn Kali off, then all 14 fit').click();
    expect(api.setDesktop).toHaveBeenCalledWith('s', false);
    expect(api.checkServer).toHaveBeenCalledTimes(2);

    button('Start it anyway').click();
    expect(api.change).toHaveBeenCalledWith('s', 'open');
  });

  it('opens a session also when the server cannot be checked', async () => {
    api.checkServer.mockReturnValue(throwError(() => new Error()));
    await open(board('Draft'));
    expect([...page.querySelectorAll('button')].some((b) => b.textContent!.trim() === 'Start session')).toBe(true);
  });
});

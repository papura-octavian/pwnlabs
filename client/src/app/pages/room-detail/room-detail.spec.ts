import { ComponentFixture, TestBed } from '@angular/core/testing';
import { RoomDetail } from './room-detail';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Subject, startWith, switchMap } from 'rxjs';
import { LiveSessions } from '../../core/live/live-sessions';
import { AuthStore } from '../../core/auth/auth-store';
import { fakeToken } from '../../core/auth/token-claims';
import { RoomOrder } from '../../core/room-order';

describe('RoomDetail', () => {
  const answers = new Subject<{ sessionId: string; used: number; limit: number }>();
  let component: RoomDetail;
  let fixture: ComponentFixture<RoomDetail>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [RoomDetail],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(RoomDetail);
    component = fixture.componentInstance;
    await fixture.whenStable();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });

  it('shows the lab panel for a running lab of this room and the start button after stop', async () => {
    TestBed.resetTestingModule();
    await TestBed.configureTestingModule({
      imports: [RoomDetail],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ slug: 'sally-shop' }) } } },
      ],
    }).compileComponents();
    TestBed.inject(AuthStore).setToken('token');

    const http = TestBed.inject(HttpTestingController);
    const f = TestBed.createComponent(RoomDetail);
    http.expectOne('/api/v1/rooms/sally-shop').flush({
      slug: 'sally-shop', title: "Sally's Shop", description: 'A shop', category: 'Web', difficulty: 'Easy', points: 20,
      flags: [{ key: 'main', title: 'Main', hint: 'Look around.' }],
    });
    http.expectOne('/api/v1/labs').flush([{
      id: 'lab-1', url: 'http://127.0.0.1:25321', status: 'Running', roomSlug: 'sally-shop',
      roomTitle: "Sally's Shop", createdAt: '2026-12-18T10:00:00Z', expiresAt: '2026-12-18T11:00:00Z',
    }]);
    http.expectOne('/api/v1/users/me/rooms/sally-shop/progress').flush({ foundFlags: [], totalFlags: 1, completed: false });
    await f.whenStable();

    const element: HTMLElement = f.nativeElement;
    expect(element.querySelector('app-lab-panel')).not.toBeNull();
    expect(element.querySelector('.flags-title')?.textContent).toBe('1 flag to find');

    element.querySelector<HTMLButtonElement>('app-lab-panel .stop')!.click();
    await f.whenStable();
    element.querySelector<HTMLButtonElement>('app-lab-panel .confirm .btn-danger')!.click();
    http.expectOne('/api/v1/labs/lab-1').flush(null);
    await f.whenStable();

    expect(element.querySelector('app-lab-panel')).toBeNull();
    expect(element.textContent).toContain('Start lab');
    http.verify();
  });

  it('shows the starting account only when the room has one', async () => {
    TestBed.resetTestingModule();
    await TestBed.configureTestingModule({
      imports: [RoomDetail],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ slug: 'shop' }) } } },
      ],
    }).compileComponents();

    const http = TestBed.inject(HttpTestingController);
    const f = TestBed.createComponent(RoomDetail);
    http.expectOne('/api/v1/rooms/shop').flush({
      slug: 'shop', title: 'Shop', description: 'A shop', category: 'Web', difficulty: 'Medium', points: 40,
      startingAccount: { username: 'player', password: 'secret123' },
    });
    await f.whenStable();

    const account = (f.nativeElement as HTMLElement).querySelector('.account');
    expect(account?.textContent).toContain('player');
    expect(account?.textContent).toContain('secret123');
    http.verify();
  });

  it('leads a teacher to the rooms before and after it', async () => {
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]), provideHttpClient(), provideHttpClientTesting(),
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ slug: 'b' }) } } },
      ],
    });
    TestBed.inject(AuthStore).setToken(fakeToken({ username: 'maria', role: 'Teacher' }));
    const room = (slug: string, difficulty: string) => ({ slug, title: slug, description: '', category: 'Web', difficulty, points: 10 });
    const http = TestBed.inject(HttpTestingController);
    const show = async () => {
      const f = TestBed.createComponent(RoomDetail);
      f.detectChanges();
      http.match('/api/v1/rooms').forEach((request) => request.flush([room('c', 'Hard'), room('b', 'Easy'), room('a', 'Intro')]));
      await f.whenStable();
      const page = f.nativeElement as HTMLElement;
      expect(page.querySelector('app-back a')!.getAttribute('href')).toBe('/rooms');
      return [...page.querySelectorAll('.where nav > *')].map((way) => way.getAttribute('href'));
    };
    // Opened from its address: the usual order of the list.
    expect(await show()).toEqual(['/rooms/a', '/rooms/c']);

    // From a list with a filter: only what was in it, and nothing after the last one.
    TestBed.inject(RoomOrder).keep(['x', 'b']);
    expect(await show()).toEqual(['/rooms/x', null]);
  });

  it.each([[true, '/kali'], [false, null]])('gives a teacher the Kali of the server, if it has one: %s', async (isOffered, link) => {
    TestBed.resetTestingModule();
    await TestBed.configureTestingModule({
      imports: [RoomDetail],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ slug: 'long-corridor' }) } } },
      ],
    }).compileComponents();
    TestBed.inject(AuthStore).setToken('token');

    const http = TestBed.inject(HttpTestingController);
    const f = TestBed.createComponent(RoomDetail);
    http.expectOne('/api/v1/rooms/long-corridor').flush({
      slug: 'long-corridor', title: 'The Long Corridor', description: 'A corridor', category: 'Pivoting', difficulty: 'Hard', points: 50, needsKali: true,
    });
    http.expectOne('/api/v1/desktop').flush({ isRunning: false, isOffered });
    http.expectOne('/api/v1/labs').flush([{
      id: 'lab-1', url: 'http://127.0.0.1:25321', status: 'Running', roomSlug: 'long-corridor',
      roomTitle: 'The Long Corridor', createdAt: '2026-12-18T10:00:00Z', expiresAt: '2026-12-18T11:00:00Z',
    }]);
    await f.whenStable();

    expect((f.nativeElement as HTMLElement).querySelector('.open-kali')?.getAttribute('href') ?? null).toBe(link);
  });

  it('shows the new end of a lab when the teacher adds time', async () => {
    const changed = new Subject<number>();
    TestBed.resetTestingModule();
    await TestBed.configureTestingModule({
      imports: [RoomDetail],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        {
          provide: LiveSessions,
          useValue: { answers, watch: (load: () => never) => changed.pipe(startWith(0), switchMap(load)) },
        },
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { paramMap: convertToParamMap({ slug: 'parcel-duel', sessionId: 's1' }) } },
        },
      ],
    }).compileComponents();

    const http = TestBed.inject(HttpTestingController);
    const f = TestBed.createComponent(RoomDetail);
    const lab = (minutes: number) => ({
      id: 'lab-1', url: 'http://127.0.0.1:25321', status: 'Running', roomSlug: 'parcel-duel', roomTitle: 'Parcel Duel',
      sessionId: 's1', createdAt: new Date().toISOString(), expiresAt: new Date(Date.now() + minutes * 60_000).toISOString(),
    });
    http.expectOne('/api/v1/labs').flush([lab(10)]);
    http.expectOne((r) => r.url.includes('/s1/rooms/')).flush({
      room: { slug: 'parcel-duel', title: 'Parcel Duel', description: 'd', category: 'Web', difficulty: 'Medium', points: 40, players: 2, flags: [] },
      progress: { foundFlags: [], totalFlags: 0, completed: false }, sessionName: 'Lesson', status: 'Open', hasDesktop: false, aiAnswers: { used: 38, limit: 100 },
    });
    await f.whenStable();
    expect(f.nativeElement.querySelector('.count').textContent).toContain('62 of 100 left');
    answers.next({ sessionId: 'other', used: 99, limit: 100 });
    answers.next({ sessionId: 's1', used: 39, limit: 100 });
    await f.whenStable();
    expect(f.nativeElement.querySelector('.count').textContent).toContain('61 of 100 left');
    expect(f.nativeElement.querySelector('.time-left').textContent).toMatch(/(9:5\d|10 min) left/);

    changed.next(0);
    http.expectOne('/api/v1/labs').flush([lab(15)]);
    await f.whenStable();
    expect(f.nativeElement.querySelector('.time-left').textContent).toContain('15 min left');
  });

  it('offers a new lab only when it knows that none runs, follows a pause and ignores old answers', async () => {
    const changed = new Subject<number>();
    TestBed.resetTestingModule();
    await TestBed.configureTestingModule({
      imports: [RoomDetail],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        {
          provide: LiveSessions,
          useValue: { answers, watch: (load: () => never) => changed.pipe(startWith(0), switchMap(load)) },
        },
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { paramMap: convertToParamMap({ slug: 'pwnpad', sessionId: 's1' }) } },
        },
      ],
    }).compileComponents();
    TestBed.inject(AuthStore).setToken('token');

    const http = TestBed.inject(HttpTestingController);
    const f = TestBed.createComponent(RoomDetail);
    const element: HTMLElement = f.nativeElement;
    const answer = (status: string) =>
      http.expectOne((r) => r.url.includes('/s1/rooms/')).flush({
        room: { slug: 'pwnpad', title: 'PwnPad', description: 'd', category: 'Web', difficulty: 'Easy', points: 20, flags: [] },
        progress: { foundFlags: [], totalFlags: 0, completed: false }, sessionName: 'Lesson', status, hasDesktop: false,
      });
    const lab = {
      id: 'lab-1', url: 'http://127.0.0.1:25321', status: 'Running', roomSlug: 'pwnpad', roomTitle: 'PwnPad',
      sessionId: 's1', createdAt: new Date().toISOString(), expiresAt: new Date(Date.now() + 600_000).toISOString(),
    };

    answer('Open');
    await f.whenStable();
    expect(element.textContent).not.toContain('Start lab');

    http.expectOne('/api/v1/labs').flush([lab]);
    await f.whenStable();
    expect(element.querySelector('app-lab-panel')).not.toBeNull();

    // The page asks for the labs, and the student stops the lab before the answer comes.
    changed.next(0);
    answer('Paused');
    const old = http.expectOne('/api/v1/labs');
    element.querySelector<HTMLButtonElement>('app-lab-panel .stop')!.click();
    await f.whenStable();
    element.querySelector<HTMLButtonElement>('app-lab-panel .confirm .btn-danger')!.click();
    http.expectOne('/api/v1/labs/lab-1').flush(null);
    old.flush([lab]);
    await f.whenStable();
    expect(element.querySelector('app-lab-panel')).toBeNull();
    expect(element.textContent).toContain('The session is paused');
  });

  it('shows where this room is among the rooms of the session', async () => {
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      imports: [RoomDetail],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: LiveSessions, useValue: { answers, watch: (load: () => never) => load() } },
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ slug: 'b', sessionId: 's9' }) } } },
      ],
    });
    const http = TestBed.inject(HttpTestingController);
    const f = TestBed.createComponent(RoomDetail);
    const element: HTMLElement = f.nativeElement;
    const room = (slug: string, foundFlags: number) =>
      ({ slug, title: slug, category: 'Web', difficulty: 'Easy', points: 20, foundFlags, totalFlags: 1, needsKali: false, tried: false });
    http.expectOne('/api/v1/my-sessions/s9').flush({
      id: 's9', name: 'Lesson', status: 'Open', isExam: false, hasDesktop: false, endsAt: '2099-01-01T00:00:00Z', pausedAt: null, closedAt: null,
      rooms: [room('a', 1), room('b', 0), room('c', 0)], hints: [], leaderboard: null,
    });
    await f.whenStable();

    expect(element.querySelector('.where')?.textContent).toContain('Room 2 of 3');
    const cells = [...element.querySelectorAll('app-room-strip a')];
    expect(cells.map((cell) => [...cell.classList].sort().join(' '))).toEqual(['cell solved', 'cell now tried', 'cell']);
    expect(cells[2].getAttribute('href')).toBe('/my-sessions/s9/rooms/c');
  });

  describe('a room with several flags', () => {
    const room = {
      slug: 'sally-shop-advanced', title: "Sally's Shop Advanced", category: 'Web', difficulty: 'Medium', points: 40,
      description: 'First paragraph.\n\nSecond paragraph.',
      flags: [
        { key: 'history', title: 'Old history', hint: 'The past.' },
        { key: 'server', title: 'Behind the counter', hint: 'Plain text.' },
        { key: 'premium', title: 'Members only', hint: 'Become one.' },
      ],
    };

    async function render(progress: object, change: object = {}) {
      TestBed.resetTestingModule();
      await TestBed.configureTestingModule({
        imports: [RoomDetail],
        providers: [
          provideRouter([]),
          provideHttpClient(),
          provideHttpClientTesting(),
          { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ slug: room.slug }) } } },
        ],
      }).compileComponents();
      TestBed.inject(AuthStore).setToken('token');

      const http = TestBed.inject(HttpTestingController);
      const f = TestBed.createComponent(RoomDetail);
      http.expectOne(`/api/v1/rooms/${room.slug}`).flush({ ...room, ...change });
      http.expectOne('/api/v1/labs').flush([{
        id: 'lab-1', url: 'http://127.0.0.1:25321', status: 'Running', roomSlug: room.slug,
        roomTitle: room.title, createdAt: '2026-12-18T10:00:00Z', expiresAt: '2099-12-18T11:00:00Z',
      }]);
      http.expectOne(`/api/v1/users/me/rooms/${room.slug}/progress`).flush(progress);
      await f.whenStable();
      return { f, http, element: f.nativeElement as HTMLElement };
    }

    it('lists the flags with their hints and marks the found ones', async () => {
      const { element, http } = await render({ foundFlags: ['server'], totalFlags: 3, completed: false });

      const rows = element.querySelectorAll('.flag-list .flag');
      expect(rows.length).toBe(3);
      expect(rows[0].textContent).toContain('Old history');
      expect(rows[0].textContent).toContain('The past.');
      expect(rows[0].querySelector('.cell')?.getAttribute('aria-label')).toBe('Not found yet');
      expect(rows[1].classList).toContain('found');
      // The green box says it; there is no word next to it.
      expect(rows[1].querySelector('.cell')?.getAttribute('aria-label')).toBe('Found');
      expect(rows[1].textContent).not.toContain('Found');
      expect(element.querySelector('.flags-title')?.textContent).toBe('1 of 3 flags found');
      expect(element.querySelectorAll('.about p').length).toBe(2);
      http.verify();
    });

    it('shows only how many flags there are when the room hides them, and the name of a found one', async () => {
      const { f, element, http } = await render({ foundFlags: [], totalFlags: 12, completed: false }, { hiddenFlags: true, flags: [] });
      expect(element.querySelector('.flags-title')?.textContent).toBe('12 flags to find');
      expect(element.querySelectorAll('app-hidden-flags .cell').length).toBe(12);
      expect(element.querySelector('.names')).toBeNull();

      element.querySelector<HTMLInputElement>('.flag-form input')!.value = 'pwnlabs{x}';
      element.querySelector('.flag-form')!.dispatchEvent(new Event('submit'));
      http.expectOne('/api/v1/labs/lab-1/flag').flush({
        correct: true, flagKey: 'login', flagTitle: 'SQL injection', alreadyFound: false, foundCount: 1, totalCount: 12, roomCompleted: false,
      });
      await f.whenStable();

      expect(element.querySelector('.flags-title')?.textContent).toBe('1 of 12 flags found');
      expect(element.querySelectorAll('app-hidden-flags .solved').length).toBe(1);
      expect(element.querySelector('.names')?.textContent).toContain('SQL injection');
      http.verify();
    });

    it('marks every flag when the room is completed', async () => {
      const { element, http } = await render({ foundFlags: ['history', 'server', 'premium'], totalFlags: 3, completed: true });

      expect(element.querySelector('.flags-title')?.textContent).toBe('3 of 3 flags found');
      expect(element.querySelectorAll('.flag.found').length).toBe(3);
      http.verify();
    });

    it('marks a flag found as soon as the lab panel accepts it', async () => {
      const { f, element, http } = await render({ foundFlags: [], totalFlags: 3, completed: false });

      element.querySelector<HTMLInputElement>('.flag-form input')!.value = 'pwnlabs{x}';
      element.querySelector('.flag-form')!.dispatchEvent(new Event('submit'));
      http.expectOne('/api/v1/labs/lab-1/flag').flush({
        correct: true, flagKey: 'history', flagTitle: 'Old history', alreadyFound: false,
        foundCount: 1, totalCount: 3, roomCompleted: false,
      });
      await f.whenStable();

      expect(element.querySelector('.flag-list .flag')?.classList).toContain('found');
      expect(element.querySelector('.flags-title')?.textContent).toBe('1 of 3 flags found');
      http.verify();
    });
  });
});

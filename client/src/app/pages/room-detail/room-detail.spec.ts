import { ComponentFixture, TestBed } from '@angular/core/testing';
import { RoomDetail } from './room-detail';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { AuthStore } from '../../core/auth/auth-store';

describe('RoomDetail', () => {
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
    expect(element.querySelector('.facts')?.textContent).toContain('Not solved yet');
    expect(element.querySelector('.flag-list')).toBeNull();

    element.querySelector<HTMLButtonElement>('app-lab-panel .stop')!.click();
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

    async function render(progress: object) {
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
      http.expectOne(`/api/v1/rooms/${room.slug}`).flush(room);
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
      expect(rows[0].textContent).toContain('Not found');
      expect(rows[1].classList).toContain('found');
      expect(rows[1].textContent).toContain('Found');
      expect(element.querySelector('.facts')?.textContent).toContain('1/3 flags');
      expect(element.querySelectorAll('.about p').length).toBe(2);
      http.verify();
    });

    it('shows Completed when every flag is found', async () => {
      const { element, http } = await render({ foundFlags: ['history', 'server', 'premium'], totalFlags: 3, completed: true });

      expect(element.querySelector('.facts')?.textContent).toContain('Completed');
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
      expect(element.querySelector('.facts')?.textContent).toContain('1/3 flags');
      http.verify();
    });
  });
});

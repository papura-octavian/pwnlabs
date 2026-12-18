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
    });
    http.expectOne('/api/v1/labs').flush([{
      id: 'lab-1', url: 'http://127.0.0.1:25321', status: 'Running', roomSlug: 'sally-shop',
      roomTitle: "Sally's Shop", createdAt: '2026-12-18T10:00:00Z', expiresAt: '2026-12-18T11:00:00Z',
    }]);
    http.expectOne('/api/v1/users/me/solves').flush([]);
    await f.whenStable();

    const element: HTMLElement = f.nativeElement;
    expect(element.querySelector('app-lab-panel')).not.toBeNull();
    expect(element.querySelector('.facts')?.textContent).toContain('Not solved yet');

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
});

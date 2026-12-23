import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Rooms } from './rooms';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { AuthStore } from '../../core/auth/auth-store';

describe('Rooms', () => {
  let fixture: ComponentFixture<Rooms>;
  let http: HttpTestingController;

  const room = {
    slug: 'sally-shop',
    title: "Sally's Shop",
    description: 'A shop',
    category: 'Web',
    difficulty: 'Easy',
    points: 20,
  };

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [Rooms],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
      ]
    }).compileComponents();

    http = TestBed.inject(HttpTestingController);
  });

  it('should create', async () => {
    fixture = TestBed.createComponent(Rooms);
    await fixture.whenStable();
    expect(fixture.componentInstance).toBeTruthy();
  });

  it('says that there are no rooms only after the answer', async () => {
    fixture = TestBed.createComponent(Rooms);
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).not.toContain('No rooms available');

    http.expectOne('/api/v1/rooms').flush([]);
    await fixture.whenStable();
    expect(fixture.nativeElement.textContent).toContain('No rooms available');
  });

  it('does not ask for solves when logged out', async () => {
    fixture = TestBed.createComponent(Rooms);
    http.expectOne('/api/v1/rooms').flush([room]);
    await fixture.whenStable();

    http.expectNone('/api/v1/users/me/solves');
    expect(fixture.nativeElement.querySelector('.solved')).toBeNull();
  });

  it('marks the rooms the user has solved', async () => {
    TestBed.inject(AuthStore).setToken('token');
    fixture = TestBed.createComponent(Rooms);
    http.expectOne('/api/v1/rooms').flush([room]);
    http.expectOne('/api/v1/users/me/solves').flush(['sally-shop']);
    await fixture.whenStable();

    expect(fixture.nativeElement.querySelector('.solved')?.textContent).toContain('Solved');
    http.verify();
  });
});

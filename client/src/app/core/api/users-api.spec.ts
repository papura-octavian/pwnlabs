import { RoomProgress } from './room.model';
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { UsersApi } from './users-api';

describe('UsersApi', () => {
  let service: UsersApi;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    service = TestBed.inject(UsersApi);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('getMe sends GET /api/v1/users/me', () => {
    let username: string | undefined;
    service.getMe().subscribe((user) => (username = user.username));

    const req = http.expectOne('/api/v1/users/me');
    expect(req.request.method).toBe('GET');
    req.flush({ id: '1', username: 'alice', email: 'alice@example.com', role: 'Player' });

    expect(username).toBe('alice');
  });

  it('getMySolves sends GET /api/v1/users/me/solves', () => {
    let result: string[] | undefined;
    service.getMySolves().subscribe((slugs) => (result = slugs));

    const req = http.expectOne('/api/v1/users/me/solves');
    expect(req.request.method).toBe('GET');
    req.flush(['sally-shop']);

    expect(result).toEqual(['sally-shop']);
  });

  it('getMyRoomProgress sends GET /api/v1/users/me/rooms/{slug}/progress', () => {
    let result: RoomProgress | undefined;
    service.getMyRoomProgress('sally-shop-advanced').subscribe((progress) => (result = progress));

    const req = http.expectOne('/api/v1/users/me/rooms/sally-shop-advanced/progress');
    expect(req.request.method).toBe('GET');
    req.flush({ foundFlags: ['history'], totalFlags: 3, completed: false });

    expect(result).toEqual({ foundFlags: ['history'], totalFlags: 3, completed: false });
  });
});

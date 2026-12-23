import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { AuthStore } from './auth/auth-store';
import { fakeToken } from './auth/token-claims';
import { RoomStars } from './room-stars';

describe('RoomStars', () => {
  let http: HttpTestingController;
  let stars: RoomStars;

  const signIn = (sub: string, role: 'Teacher' | 'Student') => {
    TestBed.inject(AuthStore).setToken(fakeToken({ sub, role }));
    TestBed.tick();
  };
  const slugs = () => [...stars.slugs()];

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    stars = TestBed.inject(RoomStars);
  });

  afterEach(() => http.verify());

  it('loads the stars of the teacher who is signed in, and none for a student', () => {
    signIn('t1', 'Teacher');
    http.expectOne('/api/v1/rooms/starred').flush(['shop']);
    expect(slugs()).toEqual(['shop']);

    signIn('t2', 'Teacher');
    expect(slugs()).toEqual([]);
    http.expectOne('/api/v1/rooms/starred').flush(['locks']);
    expect(slugs()).toEqual(['locks']);

    signIn('s1', 'Student');
    expect(slugs()).toEqual([]);
  });

  it('changes a star at once and saves the clicks in their order', () => {
    signIn('t1', 'Teacher');
    http.expectOne('/api/v1/rooms/starred').flush([]);

    stars.toggle('shop');
    expect(slugs()).toEqual(['shop']);
    stars.toggle('shop');
    expect(slugs()).toEqual([]);

    http.expectNone({ method: 'DELETE', url: '/api/v1/rooms/shop/star' });
    http.expectOne({ method: 'PUT', url: '/api/v1/rooms/shop/star' }).flush(null);
    http.expectOne({ method: 'DELETE', url: '/api/v1/rooms/shop/star' }).flush(null);
  });

  it('takes a star back when the server did not save it, and still saves the next one', () => {
    signIn('t1', 'Teacher');
    http.expectOne('/api/v1/rooms/starred').flush([]);

    stars.toggle('shop');
    http.expectOne('/api/v1/rooms/shop/star').flush(null, { status: 500, statusText: 'Error' });
    expect(slugs()).toEqual([]);

    stars.toggle('locks');
    http.expectOne('/api/v1/rooms/locks/star').flush(null);
    expect(slugs()).toEqual(['locks']);
  });
});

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

  it('getMySolves sends GET /api/v1/users/me/solves', () => {
    let result: string[] | undefined;
    service.getMySolves().subscribe((slugs) => (result = slugs));

    const req = http.expectOne('/api/v1/users/me/solves');
    expect(req.request.method).toBe('GET');
    req.flush(['sally-shop']);

    expect(result).toEqual(['sally-shop']);
  });
});

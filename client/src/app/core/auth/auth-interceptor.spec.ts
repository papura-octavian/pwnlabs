import { TestBed } from '@angular/core/testing';
import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { authInterceptor } from './auth-interceptor';
import { AuthStore } from './auth-store';

describe('authInterceptor', () => {
  let http: HttpClient;
  let httpTesting: HttpTestingController;
  let authStore: AuthStore;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpClient);
    httpTesting = TestBed.inject(HttpTestingController);
    authStore = TestBed.inject(AuthStore);
  });

  afterEach(() => httpTesting.verify());

  it('adds the bearer token to API requests when logged in', () => {
    authStore.setToken('abc');

    http.get('/api/v1/labs').subscribe();

    const req = httpTesting.expectOne('/api/v1/labs');
    expect(req.request.headers.get('Authorization')).toBe('Bearer abc');
    req.flush([]);
  });

  it('does not add a header when logged out', () => {
    http.get('/api/v1/labs').subscribe();

    const req = httpTesting.expectOne('/api/v1/labs');
    expect(req.request.headers.has('Authorization')).toBe(false);
    req.flush([]);
  });

  it('does not send the token to other hosts', () => {
    authStore.setToken('abc');

    http.get('https://example.com/data').subscribe();

    const req = httpTesting.expectOne('https://example.com/data');
    expect(req.request.headers.has('Authorization')).toBe(false);
    req.flush({});
  });

  it('refreshes the token on 401 and retries the request', () => {
    authStore.setToken('old');
    let result: unknown;
    http.get('/api/v1/labs').subscribe((r) => (result = r));

    httpTesting.expectOne('/api/v1/labs').flush(null, { status: 401, statusText: 'Unauthorized' });
    httpTesting.expectOne('/api/v1/auth/refresh').flush({ accessToken: 'new', expiresAt: '' });

    const retry = httpTesting.expectOne('/api/v1/labs');
    expect(retry.request.headers.get('Authorization')).toBe('Bearer new');
    retry.flush([]);
    expect(result).toEqual([]);
  });

  it('uses a single refresh for concurrent 401s', () => {
    authStore.setToken('old');
    http.get('/api/v1/labs').subscribe();
    http.get('/api/v1/rooms').subscribe();

    httpTesting.expectOne('/api/v1/labs').flush(null, { status: 401, statusText: 'Unauthorized' });
    httpTesting.expectOne('/api/v1/rooms').flush(null, { status: 401, statusText: 'Unauthorized' });
    httpTesting.expectOne('/api/v1/auth/refresh').flush({ accessToken: 'new', expiresAt: '' });

    httpTesting.expectOne('/api/v1/labs').flush([]);
    httpTesting.expectOne('/api/v1/rooms').flush([]);
  });

  it('does not refresh when an auth endpoint returns 401', () => {
    http.post('/api/v1/auth/login', {}).subscribe({ error: () => {} });

    httpTesting.expectOne('/api/v1/auth/login').flush(null, { status: 401, statusText: 'Unauthorized' });
    httpTesting.expectNone('/api/v1/auth/refresh');
  });

  it('logs out when the refresh fails', () => {
    authStore.setToken('old');
    http.get('/api/v1/labs').subscribe({ error: () => {} });

    httpTesting.expectOne('/api/v1/labs').flush(null, { status: 401, statusText: 'Unauthorized' });
    httpTesting.expectOne('/api/v1/auth/refresh').flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(authStore.isLoggedIn()).toBe(false);
  });

});

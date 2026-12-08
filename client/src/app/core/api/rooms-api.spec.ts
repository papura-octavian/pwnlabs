import { TestBed } from '@angular/core/testing';
import { RoomsApi } from './rooms-api';
import { provideHttpClient } from '@angular/common/http';

describe('RoomsApi', () => {
  let service: RoomsApi;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient()]
    });
    service = TestBed.inject(RoomsApi);
  });

  it('should be created', () => {
    expect(service).toBeTruthy();
  });
});

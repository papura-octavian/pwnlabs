import { TestBed } from '@angular/core/testing';
import { LabsApi } from './labs-api';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';

describe('LabsApi', () => {
  let service: LabsApi;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    service = TestBed.inject(LabsApi);
  });

  it('should be created', () => {
    expect(service).toBeTruthy();
  });
});

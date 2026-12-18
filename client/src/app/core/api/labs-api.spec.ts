import { TestBed } from '@angular/core/testing';
import { LabsApi } from './labs-api';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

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

  it('submitFlag sends POST /api/v1/labs/{labId}/flag with the flag in the body', () => {
    const http = TestBed.inject(HttpTestingController);
    let correct: boolean | undefined;
    service.submitFlag('lab-1', 'pwnlabs{abc}').subscribe((response) => (correct = response.correct));

    const req = http.expectOne('/api/v1/labs/lab-1/flag');
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ flag: 'pwnlabs{abc}' });
    req.flush({ correct: true });

    expect(correct).toBe(true);
    http.verify();
  });
});

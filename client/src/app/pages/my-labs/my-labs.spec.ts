import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MyLabs } from './my-labs';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';

describe('MyLabs', () => {
  let component: MyLabs;
  let fixture: ComponentFixture<MyLabs>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [MyLabs],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(MyLabs);
    component = fixture.componentInstance;
    await fixture.whenStable();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });

  it('submits a flag and shows the result for that lab', async () => {
    const http = TestBed.inject(HttpTestingController);
    http.expectOne('/api/v1/labs').flush([
      {
        id: 'lab-1',
        url: 'http://127.0.0.1:25321',
        status: 'Running',
        roomSlug: 'sally-shop',
        roomTitle: "Sally's Shop",
        createdAt: '2026-12-18T10:00:00Z',
        expiresAt: '2026-12-18T11:00:00Z',
      },
    ]);
    await fixture.whenStable();

    const element: HTMLElement = fixture.nativeElement;
    const input = element.querySelector<HTMLInputElement>('.flag-form input')!;
    input.value = 'pwnlabs{abc}';
    element.querySelector('.flag-form')!.dispatchEvent(new Event('submit'));

    const req = http.expectOne('/api/v1/labs/lab-1/flag');
    expect(req.request.body).toEqual({ flag: 'pwnlabs{abc}' });
    req.flush({ correct: true });
    await fixture.whenStable();

    expect(element.querySelector('.success')?.textContent).toContain('Correct!');
    http.verify();
  });
});

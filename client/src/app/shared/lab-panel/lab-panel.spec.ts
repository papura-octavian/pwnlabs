import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { LabPanel } from './lab-panel';
import { Lab } from '../../core/api/lab.model';

describe('LabPanel', () => {
  let fixture: ComponentFixture<LabPanel>;
  let http: HttpTestingController;

  // Started 20 minutes ago, 40 minutes left.
  const now = Date.now();
  const lab: Lab = {
    id: 'lab-1',
    url: 'http://127.0.0.1:25321',
    status: 'Running',
    roomSlug: 'sally-shop',
    roomTitle: "Sally's Shop",
    createdAt: new Date(now - 20 * 60_000).toISOString(),
    expiresAt: new Date(now + 40 * 60_000).toISOString(),
  };

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [LabPanel],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();

    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(LabPanel);
    fixture.componentRef.setInput('lab', lab);
    await fixture.whenStable();
  });

  afterEach(() => http.verify());

  function submit(flag: string): void {
    const element: HTMLElement = fixture.nativeElement;
    element.querySelector<HTMLInputElement>('.flag-form input')!.value = flag;
    element.querySelector('.flag-form')!.dispatchEvent(new Event('submit'));
  }

  it('shows the lab url', () => {
    expect(fixture.nativeElement.querySelector('.lab-link a').getAttribute('href')).toBe(lab.url);
  });

  it('shows the time left as text and as a bar', () => {
    const element: HTMLElement = fixture.nativeElement;
    expect(element.querySelector('.time-left')?.textContent).toMatch(/(39:5\d|40:00) left/);

    const width = parseFloat(element.querySelector<HTMLElement>('.time-left .bar')!.style.width);
    expect(width).toBeGreaterThan(66);
    expect(width).toBeLessThanOrEqual(67);
  });

  it('submits a flag and shows a correct answer', async () => {
    let solvedSlug: string | undefined;
    fixture.componentInstance.solved.subscribe((slug) => (solvedSlug = slug));
    submit('pwnlabs{abc}');

    const req = http.expectOne('/api/v1/labs/lab-1/flag');
    expect(req.request.body).toEqual({ flag: 'pwnlabs{abc}' });
    req.flush({ correct: true });
    await fixture.whenStable();

    expect(fixture.nativeElement.querySelector('.success')?.textContent).toContain('Correct');
    expect(solvedSlug).toBe('sally-shop');
  });

  it('shows a wrong answer', async () => {
    submit('pwnlabs{nope}');
    http.expectOne('/api/v1/labs/lab-1/flag').flush({ correct: false });
    await fixture.whenStable();

    expect(fixture.nativeElement.querySelector('.error')?.textContent).toContain('Wrong flag');
  });

  it('emits stopped after the lab is stopped', () => {
    let stoppedId: string | undefined;
    fixture.componentInstance.stopped.subscribe((id) => (stoppedId = id));

    fixture.nativeElement.querySelector('.stop').click();
    const req = http.expectOne('/api/v1/labs/lab-1');
    expect(req.request.method).toBe('DELETE');
    req.flush(null);

    expect(stoppedId).toBe('lab-1');
  });
});

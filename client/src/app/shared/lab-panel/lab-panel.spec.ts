import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { LabPanel } from './lab-panel';
import { Lab, SubmitFlagResponse } from '../../core/api/lab.model';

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
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();

    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(LabPanel);
    fixture.componentRef.setInput('lab', lab);
    await fixture.whenStable();
  });

  afterEach(() => http.verify());

  it('says how many AI answers are left, only where they are counted', async () => {
    const element: HTMLElement = fixture.nativeElement;
    expect(element.querySelector('.answers')).toBeNull();
    fixture.componentRef.setInput('answers', { used: 40, limit: 100 });
    await fixture.whenStable();
    expect(element.querySelector('.count')!.textContent).toBe('AI answers in this session60 of 100 left');
    expect(element.querySelector<HTMLElement>('.left i')!.style.width).toBe('60%');

    // The teacher took some away.
    fixture.componentRef.setInput('answers', { used: 40, limit: 20 });
    await fixture.whenStable();
    expect(element.querySelector('.count')!.textContent).toContain('0 of 20 left');
    expect(element.querySelector('.answers [role=status]')!.textContent).toContain('Ask your teacher for more answers.');
  });

  function submit(flag: string): void {
    const element: HTMLElement = fixture.nativeElement;
    element.querySelector<HTMLInputElement>('.flag-form input')!.value = flag;
    element.querySelector('.flag-form')!.dispatchEvent(new Event('submit'));
  }

  it('counts the time that was just added, and offers no more once the room is solved', async () => {
    const element: HTMLElement = fixture.nativeElement;
    expect(element.querySelector('app-more-time')).toBeNull();
    const extension = { minutes: 60, left: 2, anyTime: true, windowMinutes: 15, untilSessionEnds: false };
    fixture.componentRef.setInput('lab', { ...lab, extension });
    await fixture.whenStable();

    element.querySelector<HTMLElement>('app-more-time button')!.click();
    http.expectOne('/api/v1/labs/lab-1/extend').flush({
      ...lab, expiresAt: new Date(now + 100 * 60_000).toISOString(), extension: { ...extension, left: 1, anyTime: false },
    });
    await fixture.whenStable();
    expect(element.querySelector('.time-left')!.textContent).toBe('1 h 40 min left');
    expect(element.querySelector('app-more-time')!.textContent).toContain('You can add time again when 15 minutes are left.');

    submit('pwnlabs{last}');
    http.expectOne('/api/v1/labs/lab-1/flag').flush({
      correct: true, flagTitle: 'Last', foundCount: 2, totalCount: 2, roomCompleted: true, labExpiresAt: new Date(now + 5 * 60_000).toISOString(),
    });
    await fixture.whenStable();
    expect(element.querySelector('app-more-time')).toBeNull();
  });

  it('shows the lab url', () => {
    expect(fixture.nativeElement.querySelector('.open-lab').getAttribute('href')).toBe(lab.url);
  });

  it('starts with the address for Kali and opens Kali in a new tab', async () => {
    fixture.componentRef.setInput('needsKali', true);
    fixture.componentRef.setInput('kali', '/my-sessions/s1/kali');
    await fixture.whenStable();
    const element: HTMLElement = fixture.nativeElement;

    expect(element.querySelector('.address code')?.textContent).toBe('http://sally-shop');
    const link = element.querySelector<HTMLAnchorElement>('.open-kali')!;
    expect(link.getAttribute('href')).toBe('/my-sessions/s1/kali');
    expect(link.target).toBe('_blank');

    element.querySelectorAll<HTMLButtonElement>('.where button')[1].click();
    await fixture.whenStable();

    expect(element.querySelector('.address code')?.textContent).toBe(lab.url);
    expect(element.querySelector('.open-kali')).toBeNull();
  });

  it('gives only the name of a whole machine, and says what this browser cannot reach', async () => {
    fixture.componentRef.setInput('lab', { ...lab, isMachine: true });
    fixture.componentRef.setInput('needsKali', true);
    fixture.componentRef.setInput('kali', '/my-sessions/s1/kali');
    await fixture.whenStable();
    const element: HTMLElement = fixture.nativeElement;
    expect(element.querySelector('.address code')?.textContent).toBe('sally-shop');

    element.querySelectorAll<HTMLButtonElement>('.where button')[1].click();
    await fixture.whenStable();
    expect(element.querySelector('.address code')?.textContent).toBe(lab.url);
    expect(element.querySelector('.about')?.textContent).toContain('answers only in the Kali of pwnlabs');
  });

  it('points to your own Kali when the session has none in the browser', async () => {
    fixture.componentRef.setInput('needsKali', true);
    await fixture.whenStable();
    const element: HTMLElement = fixture.nativeElement;

    expect(element.querySelector('.where')).toBeNull();
    expect(element.textContent).toContain('your own Kali machine');
    expect(element.querySelector('.address code')?.textContent).toBe(lab.url);
  });

  it('says that the address is for outside Kali when the session also has Kali', async () => {
    fixture.componentRef.setInput('hasKali', true);
    await fixture.whenStable();
    const element: HTMLElement = fixture.nativeElement;

    expect(element.querySelector('.where')).toBeNull();
    expect(element.querySelector('.about')?.textContent).toContain('outside Kali');
  });

  it('shows the time left as text and as a bar', () => {
    const element: HTMLElement = fixture.nativeElement;
    expect(element.querySelector('.time-left')?.textContent).toBe('40 min left');

    const width = parseFloat(element.querySelector<HTMLElement>('.progress-line .bar')!.style.width);
    expect(width).toBeGreaterThan(66);
    expect(width).toBeLessThanOrEqual(67);
  });

  it('submits a flag and shows a correct answer', async () => {
    let found: SubmitFlagResponse | undefined;
    fixture.componentInstance.flagFound.subscribe((response) => (found = response));
    submit('pwnlabs{abc}');

    const req = http.expectOne('/api/v1/labs/lab-1/flag');
    expect(req.request.body).toEqual({ flag: 'pwnlabs{abc}' });
    const response = { correct: true, flagKey: 'main', flagTitle: 'Main', foundCount: 1, totalCount: 1, roomCompleted: true };
    req.flush(response);
    await fixture.whenStable();

    expect(fixture.nativeElement.querySelector('.success')?.textContent).toContain('Correct. Room solved.');
    expect(found).toEqual(response);
  });

  it('names the flag and shows the progress in a room with several flags', async () => {
    submit('pwnlabs{abc}');
    http.expectOne('/api/v1/labs/lab-1/flag').flush({
      correct: true, flagKey: 'server', flagTitle: 'Behind the counter', alreadyFound: false,
      foundCount: 2, totalCount: 3, roomCompleted: false,
    });
    await fixture.whenStable();

    expect(fixture.nativeElement.querySelector('.success')?.textContent)
      .toContain('Correct: Behind the counter. 2 of 3 flags found.');
  });

  it('says when the last flag completes the room', async () => {
    submit('pwnlabs{abc}');
    http.expectOne('/api/v1/labs/lab-1/flag').flush({
      correct: true, flagKey: 'premium', flagTitle: 'Members only', alreadyFound: false,
      foundCount: 3, totalCount: 3, roomCompleted: true,
    });
    await fixture.whenStable();

    expect(fixture.nativeElement.querySelector('.success')?.textContent)
      .toContain('Correct: Members only. All 3 flags found, room completed.');
  });

  it('counts down to the new end after the last flag', async () => {
    submit('pwnlabs{abc}');
    http.expectOne('/api/v1/labs/lab-1/flag').flush({
      correct: true, flagKey: 'main', flagTitle: 'Main', foundCount: 1, totalCount: 1, roomCompleted: true,
      labExpiresAt: new Date(Date.now() + 5 * 60_000).toISOString(),
    });
    await fixture.whenStable();

    const element: HTMLElement = fixture.nativeElement;
    expect(element.querySelector('.time-left')?.textContent).toMatch(/stops in (4:5\d|5:00)/);
    expect(element.querySelector('.flag-form')?.textContent).toMatch(/This lab stops by itself in (4:5\d|5:00)\./);
  });

  it('says to wait after too many attempts', async () => {
    submit('pwnlabs{abc}');
    http.expectOne('/api/v1/labs/lab-1/flag').flush(
      { detail: 'Too many attempts. Wait a minute and try again.' },
      { status: 429, statusText: 'Too Many Requests' },
    );
    await fixture.whenStable();

    expect(fixture.nativeElement.querySelector('.error')?.textContent).toContain('Wait a minute');
  });

  it('says when a flag was already found', async () => {
    submit('pwnlabs{abc}');
    http.expectOne('/api/v1/labs/lab-1/flag').flush({
      correct: true, flagKey: 'history', flagTitle: 'Old history', alreadyFound: true,
      foundCount: 1, totalCount: 3, roomCompleted: false,
    });
    await fixture.whenStable();

    expect(fixture.nativeElement.querySelector('.success')?.textContent)
      .toContain('You already found this one: Old history. 1 of 3 flags found.');
  });

  it('shows a wrong answer', async () => {
    submit('pwnlabs{nope}');
    http.expectOne('/api/v1/labs/lab-1/flag').flush({ correct: false });
    await fixture.whenStable();

    expect(fixture.nativeElement.querySelector('.error')?.textContent).toContain('Wrong flag');
  });

  it('asks before a stop that could lose flags', async () => {
    fixture.nativeElement.querySelector('.stop').click();
    await fixture.whenStable();
    http.expectNone('/api/v1/labs/lab-1');
    expect(fixture.nativeElement.querySelector('.confirm').textContent).toContain('Did you send every flag you found?');
    expect(fixture.nativeElement.querySelector('.fold').classList).toContain('open');

    fixture.nativeElement.querySelector('.keep').click();
    await fixture.whenStable();
    expect(fixture.nativeElement.querySelector('.fold').classList).not.toContain('open');
    http.expectNone('/api/v1/labs/lab-1');
  });

  it('stops at once when every flag was found', () => {
    fixture.componentRef.setInput('completed', true);
    fixture.nativeElement.querySelector('.stop').click();
    http.expectOne('/api/v1/labs/lab-1').flush(null);
  });

  it('emits stopped after the lab is stopped', async () => {
    let stoppedId: string | undefined;
    fixture.componentInstance.stopped.subscribe((id) => (stoppedId = id));

    fixture.nativeElement.querySelector('.stop').click();
    await fixture.whenStable();
    fixture.nativeElement.querySelector('.confirm .btn-danger').click();
    const req = http.expectOne('/api/v1/labs/lab-1');
    expect(req.request.method).toBe('DELETE');
    req.flush(null);

    expect(stoppedId).toBe('lab-1');
  });
});

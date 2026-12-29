import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, convertToParamMap } from '@angular/router';
import { Kali } from './kali';

describe('Kali', () => {
  const url = '/api/v1/my-sessions/s1/desktop';

  async function render(isRunning: boolean, sessionId: string | null = 's1') {
    await TestBed.configureTestingModule({
      imports: [Kali],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap(sessionId ? { id: sessionId } : {}) } } },
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(Kali);
    const http = TestBed.inject(HttpTestingController);
    http.expectOne(sessionId ? url : '/api/v1/desktop').flush({ isRunning });
    await fixture.whenStable();
    return { fixture, http, element: fixture.nativeElement as HTMLElement };
  }

  it('shows only the screen, with flags, full screen and stop', async () => {
    const { element } = await render(true);
    const names = [...element.querySelectorAll('.controls button')].map((button) => button.getAttribute('aria-label') ?? button.textContent!.trim());
    expect(names).toEqual(['Flag', 'Full screen', 'Stop Kali']);
    expect(element.querySelector('app-screen')).not.toBeNull();
  });

  it('takes the whole document to full screen, messages included, and offers the way back', async () => {
    const { fixture, element } = await render(true);
    const request = vi.fn();
    document.documentElement.requestFullscreen = request;
    element.querySelector<HTMLButtonElement>('.controls [title]')!.click();
    expect(request).toHaveBeenCalledTimes(1);

    Object.defineProperty(document, 'fullscreenElement', { value: element, configurable: true });
    document.dispatchEvent(new Event('fullscreenchange'));
    await fixture.whenStable();
    expect(element.querySelector('.controls [title]')!.getAttribute('aria-label')).toBe('Leave full screen');
    delete (document as { fullscreenElement?: unknown }).fullscreenElement;
  });

  const lab = (id: string, sessionId: string | null) => ({
    id, sessionId, url: 'http://127.0.0.1:1', status: 'Running', roomSlug: id, roomTitle: `Room ${id}`,
    createdAt: '2026-12-29T10:00:00Z', expiresAt: '2099-12-29T11:00:00Z', foundFlags: 1, totalFlags: 3,
  });

  it('sends a flag to the lab of this session, without leaving Kali', async () => {
    const { fixture, http, element } = await render(true);
    element.querySelector<HTMLButtonElement>('.controls .flags')!.click();
    await fixture.whenStable();
    http.expectOne('/api/v1/labs').flush([lab('a', 's1'), lab('b', 'another')]);
    await fixture.whenStable();
    expect(element.querySelectorAll('app-kali-flag').length).toBe(1);
    expect(element.querySelectorAll('.cell.solved').length).toBe(1);

    element.querySelector<HTMLInputElement>('app-kali-flag input')!.value = ' pwnlabs{x} ';
    element.querySelector('app-kali-flag form')!.dispatchEvent(new Event('submit'));
    const sent = http.expectOne('/api/v1/labs/a/flag');
    expect(sent.request.body).toEqual({ flag: 'pwnlabs{x}' });
    sent.flush({ correct: true, flagKey: 'two', flagTitle: 'Two', foundCount: 2, totalCount: 3, roomCompleted: false });
    await fixture.whenStable();

    expect(element.querySelectorAll('.cell.solved').length).toBe(2);
    expect(element.querySelector('app-kali-flag')!.textContent).toContain('Correct: Two. 2 of 3 flags found.');
    expect(element.querySelector('app-screen')).not.toBeNull();
  });

  it('says where to start a lab when none runs', async () => {
    const { fixture, http, element } = await render(true, null);
    element.querySelector<HTMLButtonElement>('.controls .flags')!.click();
    await fixture.whenStable();
    http.expectOne('/api/v1/labs').flush([lab('a', 's1')]);
    await fixture.whenStable();

    expect(element.querySelector('app-kali-flags')!.textContent).toContain('No lab runs now');
  });

  it('stops Kali only after the student confirms', async () => {
    const { fixture, http, element } = await render(true);
    const stop = element.querySelector<HTMLButtonElement>('.controls .stop')!;

    stop.click();
    await fixture.whenStable();
    element.querySelector<HTMLButtonElement>('.question .keep')!.click();
    await fixture.whenStable();
    expect(element.querySelector('.question')).toBeNull();
    http.expectNone({ method: 'DELETE', url });

    stop.click();
    await fixture.whenStable();
    element.querySelector<HTMLButtonElement>('.question .btn-danger')!.click();
    http.expectOne({ method: 'DELETE', url }).flush(null);
    await fixture.whenStable();

    expect(element.querySelector('app-screen')).toBeNull();
    expect(element.textContent).toContain('Start Kali');
  });

  it('says before the start that the teacher can watch', async () => {
    const { element } = await render(false);
    expect(element.textContent).toContain('Your teacher can watch this screen');
  });

  it('is there for a teacher too, outside any session', async () => {
    const { fixture, http, element } = await render(false, null);
    expect(element.textContent).not.toContain('Your teacher can watch');

    element.querySelector<HTMLButtonElement>('.btn-primary')!.click();
    http.expectOne({ method: 'POST', url: '/api/v1/desktop' }).flush({ isRunning: true });
    await fixture.whenStable();
    expect(element.querySelector('app-screen')).not.toBeNull();
  });
});

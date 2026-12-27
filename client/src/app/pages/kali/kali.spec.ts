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

  it('shows only the screen, with full screen and stop', async () => {
    const { element } = await render(true);
    const names = [...element.querySelectorAll('.controls button')].map((button) => button.getAttribute('aria-label'));
    expect(names).toEqual(['Full screen', 'Stop Kali']);
    expect(element.querySelector('app-screen')).not.toBeNull();
  });

  it('takes the whole document to full screen, messages included, and offers the way back', async () => {
    const { fixture, element } = await render(true);
    const request = vi.fn();
    document.documentElement.requestFullscreen = request;
    element.querySelector<HTMLButtonElement>('.controls button')!.click();
    expect(request).toHaveBeenCalledTimes(1);

    Object.defineProperty(document, 'fullscreenElement', { value: element, configurable: true });
    document.dispatchEvent(new Event('fullscreenchange'));
    await fixture.whenStable();
    expect(element.querySelector('.controls button')!.getAttribute('aria-label')).toBe('Leave full screen');
    delete (document as { fullscreenElement?: unknown }).fullscreenElement;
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

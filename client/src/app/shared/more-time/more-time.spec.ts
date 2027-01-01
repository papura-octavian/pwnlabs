import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { LabExtension } from '../../core/api/lab.model';
import { LabsApi } from '../../core/api/labs-api';
import { MoreTime } from './more-time';

describe('MoreTime', () => {
  const api = { extend: vi.fn() };

  function show(more: Partial<LabExtension>, minutesLeft: number) {
    TestBed.configureTestingModule({ providers: [{ provide: LabsApi, useValue: api }] });
    const fixture = TestBed.createComponent(MoreTime);
    fixture.componentRef.setInput('labId', 'lab');
    fixture.componentRef.setInput('extension', { minutes: 60, left: 2, anyTime: true, windowMinutes: 15, untilSessionEnds: false, ...more });
    fixture.componentRef.setInput('remainingMs', minutesLeft * 60_000);
    fixture.detectChanges();
    const element: HTMLElement = fixture.nativeElement;
    return { fixture, element, text: element.querySelector('span')!.textContent, button: element.querySelector('button') };
  }

  it.each([
    ['the first time, at any moment', {}, 41, 'You can add time twice. The second time only in the last 15 minutes.', 'Add 1 hour', true],
    ['after that, before the last minutes', { left: 1, anyTime: false }, 98, 'You can add time again when 15 minutes are left.', 'Add 1 hour', false],
    ['in the last minutes', { left: 1, anyTime: false }, 12, 'You can add time one last time.', 'Add 1 hour', true],
    ['when the session ends sooner', { minutes: 20, untilSessionEnds: true }, 14, 'Until the session ends.', 'Add 20 min', true],
    ['when every time was used', { left: 0, anyTime: false }, 12, 'You added all the time you can. Your teacher can add more.', null, false],
    ['when the lab has the whole session', { minutes: 0, untilSessionEnds: true }, 35, 'Runs until the session ends.', null, false],
  ] as const)('says what is possible %s', (_, more, minutesLeft, text, label, open) => {
    const shown = show(more, minutesLeft);
    expect(shown.text).toBe(text);
    expect(shown.button?.textContent ?? null).toBe(label);
    expect(shown.button?.disabled ?? true).toBe(!open);
  });

  it('hands over the lab with its new end', () => {
    const lab = { id: 'lab' };
    api.extend.mockReturnValue(of(lab));
    const { fixture, button } = show({}, 41);
    const added = vi.fn();
    fixture.componentInstance.added.subscribe(added);

    button!.click();

    expect(api.extend).toHaveBeenCalledWith('lab');
    expect(added).toHaveBeenCalledWith(lab);
  });

  it('shows why the server refused', () => {
    api.extend.mockReturnValue(throwError(() => ({ status: 409, error: { detail: 'The session is paused.' } })));
    const { fixture, element, button } = show({}, 41);

    button!.click();
    fixture.detectChanges();

    expect(element.querySelector('[role=alert]')!.textContent).toBe('The session is paused.');
    expect(element.querySelector('button')!.disabled).toBe(false);
  });
});

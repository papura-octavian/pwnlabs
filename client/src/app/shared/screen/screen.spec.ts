import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { vi } from 'vitest';
import { Screen } from './screen';

// The keys and the clipboard, with a stand-in for the noVNC connection.
describe('Screen', () => {
  function render() {
    TestBed.configureTestingModule({ imports: [Screen], providers: [provideHttpClient(), provideHttpClientTesting()] });
    const fixture = TestBed.createComponent(Screen);
    fixture.componentRef.setInput('path', '/screen');
    const internals = fixture.componentInstance as unknown as { rfb: object; connect: () => Promise<void>; copyOut: (text: string) => void };
    internals.connect = async () => undefined;
    fixture.detectChanges();
    document.body.append(fixture.nativeElement);

    const canvas = document.createElement('canvas');
    canvas.tabIndex = 0;
    fixture.nativeElement.querySelector('.target').append(canvas);
    canvas.focus();

    const calls: unknown[][] = [];
    internals.rfb = {
      focus: () => canvas.focus(),
      disconnect: () => undefined,
      clipboardPasteFrom: (text: string) => calls.push(['text', text]),
      sendKey: (_: number, code: string, down?: boolean) => calls.push([code, down]),
    };
    return { canvas, calls, internals, box: fixture.nativeElement.querySelector('.paste-box') as HTMLTextAreaElement };
  }

  function press(canvas: HTMLElement, init: KeyboardEventInit): boolean {
    let reached = false;
    canvas.addEventListener('keydown', () => (reached = true), { once: true });
    canvas.dispatchEvent(new KeyboardEvent('keydown', { bubbles: true, cancelable: true, ...init }));
    return reached;
  }

  function paste(box: HTMLElement, text: string): void {
    const event = new Event('paste', { cancelable: true });
    Object.assign(event, { clipboardData: { getData: () => text } });
    box.dispatchEvent(event);
  }

  it('sends the text before the keys when Ctrl+V is pressed, and gives the focus back', () => {
    const { canvas, calls, box } = render();

    press(canvas, { code: 'ControlLeft', key: 'Control' });
    expect(press(canvas, { code: 'KeyV', key: 'v', ctrlKey: true })).toBe(false);
    paste(box, 'ls -la');

    expect(calls).toEqual([['text', 'ls -la'], ['ControlLeft', true], ['KeyV', undefined]]);
    expect(document.activeElement).toBe(canvas);
  });

  it('pastes with Ctrl+Shift+V too, as Ctrl+V, and leaves Shift as it was', () => {
    const { canvas, calls, box } = render();

    press(canvas, { code: 'ControlLeft', key: 'Control' });
    press(canvas, { code: 'ShiftRight', key: 'Shift' });
    press(canvas, { code: 'KeyV', key: 'V', ctrlKey: true, shiftKey: true });
    paste(box, 'id');

    expect(calls).toEqual([
      ['text', 'id'], ['ShiftRight', false], ['ControlLeft', true], ['KeyV', undefined], ['ShiftRight', true],
    ]);
  });

  it('does not leave Control down in Kali when it is released before the text comes', () => {
    const { canvas, calls, box } = render();

    press(canvas, { code: 'ControlRight', key: 'Control' });
    press(canvas, { code: 'KeyV', key: 'v', ctrlKey: true });
    box.dispatchEvent(new KeyboardEvent('keyup', { bubbles: true, code: 'ControlRight', key: 'Control' }));
    paste(box, 'x');

    expect(calls).toEqual([['text', 'x'], ['ControlRight', true], ['KeyV', undefined], ['ControlRight', false]]);
  });

  it('leaves every other key to Kali', () => {
    const { canvas, calls } = render();

    expect(press(canvas, { code: 'KeyC', key: 'c', ctrlKey: true })).toBe(true);
    expect(press(canvas, { code: 'KeyV', key: 'v' })).toBe(true);
    expect(calls).toEqual([]);
  });

  it('keeps the text copied in Kali when the browser refuses to take it', async () => {
    const { canvas, calls, box, internals } = render();
    vi.stubGlobal('navigator', { clipboard: { writeText: () => Promise.reject(new Error('refused')) } });
    internals.copyOut('new in Kali');
    await Promise.resolve();
    await Promise.resolve();
    vi.unstubAllGlobals();

    press(canvas, { code: 'KeyV', key: 'v', ctrlKey: true });
    paste(box, 'old');

    expect(calls).toEqual([['ControlLeft', true], ['KeyV', undefined], ['ControlLeft', false]]);
  });

  it('keeps what is on the clipboard when Kali copies nothing', () => {
    const { internals } = render();
    const writeText = vi.fn(() => Promise.resolve());
    vi.stubGlobal('navigator', { clipboard: { writeText } });

    internals.copyOut('');
    internals.copyOut('a flag');
    vi.unstubAllGlobals();

    expect(writeText.mock.calls).toEqual([['a flag']]);
  });
});

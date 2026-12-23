import { TestBed } from '@angular/core/testing';
import { MessageAlert } from './message-alert';

describe('MessageAlert', () => {
  const message = { id: 'm1', sessionName: 'Lesson', text: 'Look at the cookies.' };
  const sounds = vi.fn();
  const notifications = vi.fn();
  const held = new Set<string>();

  class FakeAudio {
    currentTime = 0;
    destination = {};
    constructor() { sounds(); }
    createOscillator = () => ({ frequency: {}, connect: (next: unknown) => next, start: vi.fn(), stop: vi.fn() });
    createGain = () => ({
      gain: { setValueAtTime: vi.fn(), linearRampToValueAtTime: vi.fn(), exponentialRampToValueAtTime: vi.fn() },
      connect: vi.fn(),
    });
    close = vi.fn();
  }

  class FakeNotification {
    static permission = 'granted';
    close = vi.fn();
    constructor(_: string, options: NotificationOptions) { notifications(options.body); }
  }

  // What the browser does: the second one to ask gets null.
  const locks = {
    request: async (name: string, _: unknown, callback: (lock: object | null) => unknown) => {
      const free = !held.has(name);
      held.add(name);
      return callback(free ? {} : null);
    },
  };

  // A MessageAlert is one per tab, so each tab here has its own.
  const tab = () => TestBed.runInInjectionContext(() => new MessageAlert());
  const setHidden = (hidden: boolean) => Object.defineProperty(document, 'hidden', { value: hidden, configurable: true });

  beforeEach(() => {
    vi.useFakeTimers();
    vi.stubGlobal('AudioContext', FakeAudio);
    vi.stubGlobal('Notification', FakeNotification);
    Object.defineProperty(navigator, 'locks', { value: locks, configurable: true });
    FakeNotification.permission = 'granted';
    held.clear();
    sounds.mockClear();
    notifications.mockClear();
  });

  afterEach(() => {
    vi.useRealTimers();
    vi.unstubAllGlobals();
    delete (navigator as { locks?: unknown }).locks;
    delete (document as { hidden?: unknown }).hidden;
  });

  it('makes one sound when a tab is on the screen, and no notification', async () => {
    setHidden(true);
    const behind = tab().announce(message);
    setHidden(false);
    await tab().announce(message);
    await vi.advanceTimersByTimeAsync(1000);
    await behind;

    expect(sounds).toHaveBeenCalledTimes(1);
    expect(notifications).not.toHaveBeenCalled();
  });

  it('notifies once through the operating system when every tab is hidden', async () => {
    setHidden(true);
    const all = [tab().announce(message), tab().announce(message)];
    await vi.advanceTimersByTimeAsync(1000);
    await Promise.all(all);

    expect(sounds).toHaveBeenCalledTimes(1);
    expect(notifications).toHaveBeenCalledExactlyOnceWith('Look at the cookies.');
  });

  it('notifies from a tab that was open before the student allowed it in another one', async () => {
    FakeNotification.permission = 'default';
    const alert = tab();
    FakeNotification.permission = 'granted';
    setHidden(true);
    const done = alert.announce(message);
    await vi.advanceTimersByTimeAsync(1000);
    await done;

    expect(notifications).toHaveBeenCalledTimes(1);
  });

  it('only makes the sound when notifications are not allowed', async () => {
    FakeNotification.permission = 'default';
    setHidden(true);
    const done = tab().announce(message);
    await vi.advanceTimersByTimeAsync(1000);
    await done;

    expect(sounds).toHaveBeenCalledTimes(1);
    expect(notifications).not.toHaveBeenCalled();
  });
});

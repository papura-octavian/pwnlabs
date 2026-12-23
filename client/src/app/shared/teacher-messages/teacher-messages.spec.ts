import { TestBed } from '@angular/core/testing';
import { Subject } from 'rxjs';
import { TeacherMessage } from '../../core/api/session.model';
import { LiveSessions } from '../../core/live/live-sessions';
import { MessageAlert } from '../../core/live/message-alert';
import { TeacherMessages } from './teacher-messages';

describe('TeacherMessages', () => {
  const messages = new Subject<TeacherMessage>();
  const announce = vi.fn();

  function render() {
    TestBed.configureTestingModule({
      imports: [TeacherMessages],
      providers: [{ provide: LiveSessions, useValue: { messages } }, { provide: MessageAlert, useValue: { announce } }],
    });
    const fixture = TestBed.createComponent(TeacherMessages);
    const texts = () => {
      fixture.detectChanges();
      return [...fixture.nativeElement.querySelectorAll('.text')].map((p) => (p as HTMLElement).textContent);
    };
    return { texts, element: fixture.nativeElement as HTMLElement };
  }

  beforeEach(() => vi.useFakeTimers());
  afterEach(() => {
    vi.useRealTimers();
    announce.mockClear();
  });

  it('shows each message for five seconds and announces it', () => {
    const { texts } = render();
    const first = { id: '1', sessionName: 'Lesson', text: 'Look at the cookies.' };

    messages.next(first);
    expect(texts()).toEqual(['Look at the cookies.']);
    expect(announce).toHaveBeenCalledExactlyOnceWith(first);

    vi.advanceTimersByTime(3000);
    messages.next({ id: '2', sessionName: 'Lesson', text: 'Ten minutes left.' });
    expect(texts()).toEqual(['Look at the cookies.', 'Ten minutes left.']);

    vi.advanceTimersByTime(2000);
    expect(texts()).toEqual(['Ten minutes left.']);
    vi.advanceTimersByTime(3000);
    expect(texts()).toEqual([]);
  });

  it('can be closed sooner, without taking the keyboard away from Kali', () => {
    const { texts, element } = render();
    messages.next({ id: '1', sessionName: 'Lesson', text: 'Hi.' });
    texts();

    const close = element.querySelector('button')!;
    const mousedown = new MouseEvent('mousedown', { bubbles: true, cancelable: true });
    close.dispatchEvent(mousedown);
    expect(mousedown.defaultPrevented).toBe(true);
    close.click();
    expect(texts()).toEqual([]);
  });
});

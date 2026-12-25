import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { SessionSummary } from '../../core/api/session.model';
import { SessionsApi } from '../../core/api/sessions-api';
import { LiveSessions } from '../../core/live/live-sessions';
import { Sessions } from './sessions';

const session = (change: Partial<SessionSummary>): SessionSummary => ({
  id: 's', name: 'Lesson', groupId: 'g', groupName: '12B', status: 'Closed', isExam: false, durationMinutes: 90, roomCount: 2,
  createdAt: '', openedAt: '2026-12-16T10:00:00Z', endsAt: '2099-12-16T11:30:00Z', closedAt: '2026-12-16T11:20:00Z', studentCount: 4, solved: [4, 1],
  ...change,
});

describe('Sessions', () => {
  async function render(sessions: SessionSummary[]): Promise<HTMLElement> {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: SessionsApi, useValue: { getAll: () => of(sessions) } },
        { provide: LiveSessions, useValue: { watch: (load: () => unknown) => load() } },
      ],
    });
    const fixture = TestBed.createComponent(Sessions);
    await fixture.whenStable();
    return fixture.nativeElement;
  }

  it('puts the session that runs first, with how many students solved each room', async () => {
    const page = await render([session({ id: 'a' }), session({ id: 'b', name: 'Marathon', status: 'Open' }), session({ id: 'c', status: 'Draft' })]);

    expect(page.querySelector('.panel h2')?.textContent).toBe('Marathon');
    const bars = [...page.querySelectorAll<HTMLElement>('.panel app-solved-bars b')].map((bar) => bar.style.height);
    expect(bars).toEqual(['100%', '25%']);
    expect([...page.querySelectorAll('.part')].map((part) => part.textContent)).toEqual(['Not started yet', 'Closed']);
    expect(page.querySelectorAll('.row').length).toBe(2);
  });

  it('says what a session is when there is none', async () => {
    const page = await render([]);
    expect(page.querySelector('.empty')?.textContent).toContain('Make the first session');
    expect(page.querySelectorAll('.part').length).toBe(0);
  });
});

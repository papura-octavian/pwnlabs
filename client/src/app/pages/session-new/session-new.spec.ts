import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { Room } from '../../core/api/room.model';
import { SessionNew } from './session-new';

const ROOMS = Array.from({ length: 52 }, (_, i) => ({
  slug: `room-${i}`, title: `Room ${i}`, description: '', category: i % 2 ? 'Web' : 'Crypto', topic: 'Topic', difficulty: 'Easy', points: 10,
  needsKali: false, players: 1, usesAi: false, flags: [],
})) as unknown as Room[];

describe('SessionNew', () => {
  let fixture: ComponentFixture<SessionNew>;
  let http: HttpTestingController;
  let page: HTMLElement;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      imports: [SessionNew],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(SessionNew);
    page = fixture.nativeElement;
    http.expectOne('/api/v1/groups').flush([{ id: 'g1', name: '10A', studentCount: 3 }]);
    http.expectOne('/api/v1/rooms').flush(ROOMS);
    await fixture.whenStable();
  });

  const button = (text: string) => [...page.querySelectorAll('button')].find((b) => b.textContent!.includes(text))!;
  const chosen = () => [...page.querySelectorAll('.chosen li span')].map((s) => s.textContent);

  async function type(selector: string, value: string) {
    const input = page.querySelector<HTMLInputElement>(selector)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    await fixture.whenStable();
  }

  async function press(text: string) {
    button(text).click();
    await fixture.whenStable();
  }

  it('makes a session of 24 hours with every room', async () => {
    await type('#name', 'Marathon');
    await type('[aria-label="Hours"]', '24');
    await type('[aria-label="Minutes"]', '0');
    await press('Choose all 52');
    expect(chosen().length).toBe(52);

    await press('Create session');

    const { body } = http.expectOne('/api/v1/sessions').request;
    expect(body.durationMinutes).toBe(1440);
    expect(body.rooms.length).toBe(52);
    expect(body).not.toHaveProperty('hours');
  });

  it('adds what the filter found after the rooms chosen before, and takes one out', async () => {
    await type('app-room-filter input', 'crypto ');
    await press('Choose these 26');
    await type('app-room-filter input', '');
    await press('Choose all 26');
    expect(chosen().length).toBe(52);
    expect(button('Choose all')).toBeUndefined();

    const first = chosen()[0];
    page.querySelector<HTMLButtonElement>('.chosen li button')!.click();
    await fixture.whenStable();
    expect(chosen()).not.toContain(first);

    await press('Take all out');
    expect(chosen()).toEqual([]);
  });

  it('refuses a session under 5 minutes', async () => {
    await type('#name', 'Short');
    await type('[aria-label="Minutes"]', '');
    await press('Choose all 52');
    await press('Create session');

    expect(page.textContent).toContain('at least 5 minutes');
    http.expectNone('/api/v1/sessions');
  });

  it('says why the server refused', async () => {
    await type('#name', 'Lesson');
    await press('Choose all 52');
    await press('Create session');
    http.expectOne('/api/v1/sessions').flush({ errors: { Rooms: ['Too many rooms.'] } }, { status: 400, statusText: 'Bad Request' });
    await fixture.whenStable();

    expect(page.textContent).toContain('Too many rooms.');
  });
});

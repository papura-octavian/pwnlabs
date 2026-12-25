import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { Room } from '../../core/api/room.model';
import { RoomFilter } from './room-filter';

describe('RoomFilter', () => {
  let fixture: ComponentFixture<RoomFilter>;
  let page: HTMLElement;

  const room = (slug: string, category: string, topic: string, difficulty: string): Room => ({
    slug, title: slug, description: '', category, topic, difficulty, points: 20,
  });
  const rooms = [
    room('shop', 'Web', 'SQL injection', 'Easy'),
    room('board', 'Web', 'XSS', 'Medium'),
    room('locks', 'Ai', 'Prompt injection', 'Easy'),
  ];

  const field = () => page.querySelector('input')!;
  const word = (slug: string) =>
    [...page.querySelectorAll<HTMLButtonElement>('.words button')].find((button) => button.textContent!.trim().startsWith(`${slug} `))!;
  const type = async (text: string) => {
    field().value = text;
    field().dispatchEvent(new Event('input'));
    await fixture.whenStable();
  };

  beforeEach(async () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    fixture = TestBed.createComponent(RoomFilter);
    page = fixture.nativeElement;
    fixture.componentRef.setInput('rooms', rooms);
    fixture.componentRef.setInput('line', '');
    await fixture.whenStable();
  });

  it('shows what was clicked, in the line and in the words', async () => {
    word('web').click();
    word('easy').click();
    await fixture.whenStable();

    expect(field().value).toBe('web easy ');
    expect(word('easy').getAttribute('aria-pressed')).toBe('true');
    expect(word('medium').getAttribute('aria-pressed')).toBe('false');
    expect(page.querySelector('.count')?.textContent).toContain('1 of 3');

    word('web').click();
    await fixture.whenStable();
    expect(field().value).toBe('easy ');
  });

  // A phone has no Tab key.
  it('offers what a half typed word can become as buttons under the line', async () => {
    const offered = () => [...page.querySelectorAll<HTMLButtonElement>('.suggested')];
    expect(offered()).toHaveLength(0);

    await type('easy sq');
    expect(offered().map((button) => button.textContent)).toEqual(['sql-injection']);
    offered()[0].click();
    await fixture.whenStable();
    expect(field().value).toBe('easy sql-injection ');
    expect(offered()).toHaveLength(0);
  });

  it('finishes a half typed word with Tab, and leaves Tab alone otherwise', async () => {
    await type('easy sq');
    expect(page.querySelector('.ghost')?.textContent).toBe('l-injection');

    const tab = new KeyboardEvent('keydown', { key: 'Tab', cancelable: true });
    field().dispatchEvent(tab);
    await fixture.whenStable();
    expect(tab.defaultPrevented).toBe(true);
    expect(field().value).toBe('easy sql-injection ');

    const next = new KeyboardEvent('keydown', { key: 'Tab', cancelable: true });
    field().dispatchEvent(next);
    expect(next.defaultPrevented).toBe(false);
  });

  it('marks a word with a minus as left out', async () => {
    await type('-web ');
    expect(page.querySelector('.marked .no')?.textContent).toBe('-web');
    expect(word('web').classList).toContain('no');
    expect(page.querySelector('.count')?.textContent).toContain('1 of 3');
  });

  it('replaces the half typed word when another one is clicked', async () => {
    await type('easy sq');
    word('web').click();
    await fixture.whenStable();
    expect(field().value).toBe('easy web ');
  });

  it('clears the line', async () => {
    await type('web ');
    page.querySelector<HTMLButtonElement>('.clear')!.click();
    await fixture.whenStable();
    expect(field().value).toBe('');
  });
});

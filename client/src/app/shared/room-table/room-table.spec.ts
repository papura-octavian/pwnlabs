import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { Room } from '../../core/api/room.model';
import { RoomTable } from './room-table';

describe('RoomTable', () => {
  let fixture: ComponentFixture<RoomTable>;
  let page: HTMLElement;
  let reachEnd: () => void;

  const room = (n: number, extra: Partial<Room> = {}): Room => ({
    slug: `room-${n}`, title: `Room ${n}`, description: '', category: 'Crypto', topic: 'Block ciphers', difficulty: 'Easy', points: 20, ...extra,
  });
  const rows = () => page.querySelectorAll('tbody tr').length;
  const show = async (inputs: Record<string, unknown>) => {
    Object.entries(inputs).forEach(([name, value]) => fixture.componentRef.setInput(name, value));
    await fixture.whenStable();
  };

  beforeEach(() => {
    vi.stubGlobal('IntersectionObserver', class {
      constructor(callback: (entries: { isIntersecting: boolean }[]) => void) {
        reachEnd = () => callback([{ isIntersecting: true }]);
      }
      observe() {}
      disconnect() {}
    });
    TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()] });
    fixture = TestBed.createComponent(RoomTable);
    page = fixture.nativeElement;
  });

  afterEach(() => vi.unstubAllGlobals());

  it('shows the memory a lab takes for each student', async () => {
    const resources = { memoryMb: 90, maxMemoryMb: 384, maxCpu: 1.5 };
    await show({ rooms: [room(1, { resources, players: 2 }), room(2, { resources: { ...resources, memoryMb: null } })] });

    const cells = [...page.querySelectorAll<HTMLElement>('td.memory')];
    expect(cells.map((cell) => cell.textContent)).toEqual(['45 MB', 'up to 384 MB']);
    expect(cells[0].title).toContain('192 MB at most');
  });

  it('adds rows only when the end comes near, and starts again for another list', async () => {
    const many = Array.from({ length: 1000 }, (_, n) => room(n));
    await show({ rooms: many });
    expect(rows()).toBe(60);

    reachEnd();
    await fixture.whenStable();
    expect(rows()).toBe(120);

    await show({ rooms: many.slice(500) });
    expect(rows()).toBe(60);
    await show({ rooms: many.slice(0, 3) });
    expect(rows()).toBe(3);
    expect(page.querySelector('.end')).toBeNull();
  });

  it('gives the word of the value that was clicked', async () => {
    const picked: string[] = [];
    fixture.componentInstance.picked.subscribe((word) => picked.push(word));
    await show({ rooms: [room(1, { usesAi: true, needsKali: true })] });

    page.querySelectorAll<HTMLButtonElement>('td button').forEach((button) => button.click());
    expect(picked).toEqual(['crypto', 'block-ciphers', 'easy', 'kali', 'ai-model']);
  });

  it('gives a star without opening or choosing the room', async () => {
    const toggled: string[] = [];
    fixture.componentInstance.toggled.subscribe((slug) => toggled.push(slug));
    await show({ rooms: [room(1), room(2)], chosen: [] });

    const star = () => page.querySelector<HTMLButtonElement>('button[aria-label="Star Room 2"]')!;
    expect(star().getAttribute('aria-pressed')).toBe('false');
    star().click();
    await fixture.whenStable();
    expect(star().getAttribute('aria-pressed')).toBe('true');
    expect(toggled).toEqual([]);
  });

  it('opens a room, or chooses it where rooms are chosen', async () => {
    const toggled: string[] = [];
    fixture.componentInstance.toggled.subscribe((slug) => toggled.push(slug));
    await show({ rooms: [room(1), room(2, { verification: 'NotTested' })] });
    expect(page.querySelector('th a')?.getAttribute('href')).toBe('/rooms/room-1');

    await show({ chosen: [] });
    const boxes = page.querySelectorAll<HTMLInputElement>('input');
    boxes[0].click();
    expect(toggled).toEqual(['room-1']);
    expect(boxes[1].disabled).toBe(true);
  });
});

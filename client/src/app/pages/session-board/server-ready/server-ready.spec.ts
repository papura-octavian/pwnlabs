import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ServerCheck } from '../../../core/api/session.model';
import { ServerReady } from './server-ready';

const check = (change: Partial<ServerCheck> = {}): ServerCheck => ({
  studentCount: 26, hasDesktop: false, fits: 26, neededMb: 4096, memoryMb: 16384, limit: null, limitCount: 0, fitsWithoutKali: false,
  worst: { rooms: ['Guestbook'], labsMb: 4096, desktopsMb: 0 },
  others: null, missingRooms: [], ai: null, ...change,
});

describe('ServerReady', () => {
  let fixture: ComponentFixture<ServerReady>;
  let page: HTMLElement;

  function show(answer: ServerCheck | null, needsKali = false): string {
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    fixture = TestBed.createComponent(ServerReady);
    fixture.componentRef.setInput('check', answer);
    fixture.componentRef.setInput('groupId', 'g');
    fixture.componentRef.setInput('needsKali', needsKali);
    fixture.detectChanges();
    page = fixture.nativeElement;
    return page.textContent!.replace(/\s+/g, ' ');
  }
  const open = () => page.querySelector('.open')!.textContent;

  it('is calm when the class is alone and fits', () => {
    const text = show(check());
    expect(text).toContain('All 26 students fitNo other class is using the server.');
    expect(text).toContain('The server has 16.0 GB for labs.');
    expect(open()).toBe('Start session');
    expect(page.querySelectorAll('.solved').length).toBe(26);
  });

  it('shows what the worst case is made of', () => {
    const text = show(check({ hasDesktop: true, neededMb: 41 * 1024, memoryMb: 56 * 1024, worst: { rooms: ['Guestbook', 'Night Shift', 'Three Doors'], labsMb: 8192, desktopsMb: 33 * 1024 } }));
    expect(text).toContain('Also when every student keeps 3 labs and Kali open the whole lesson.');
    expect(text).toContain('26 students, each with the 3 heaviest rooms open: Guestbook, Night Shift, Three Doors');
    expect([...page.querySelectorAll('.worst dd')].map((d) => d.textContent)).toEqual(['8.0 GB', '33.0 GB', '41.0 GB']);

    // One lab and no Kali: one line says it all, so there is no sum.
    expect(show(check())).toContain('26 students, each with the heaviest room open: Guestbook');
    expect(page.querySelectorAll('.worst dd').length).toBe(1);
  });

  it('says when it helps to wait for another class', () => {
    const at = new Date();
    at.setHours(11, 30, 0, 0);
    const others = { count: 1, neededMb: 14336, fitsAfter: at.toISOString() };
    const text = show(check({ fits: 13, limit: 'Memory', others }));
    expect(text).toContain('13 of 26 students fit nowAnother class is using the server until about 11:30. After that, all 26 fit.');
    expect(text).toContain('Another class: 14.0 GB');
    expect(text).toContain('and 2.0 GB are free');
    expect(page.querySelector<HTMLElement>('.mine')!.style.width).toBe('12.5%');
    expect(page.querySelector('.mine')!.classList).toContain('over');
    expect(open()).toBe('Start it anyway');

    expect(show(check({ fits: 13, limit: 'Memory', others: { ...others, count: 2 } }))).toContain('2 other classes are using the server. After about 11:30, all 26 fit.');
    expect(show(check({ fits: 0, limit: 'Memory', others: { ...others, neededMb: 20_000 } }))).toContain('16.0 GB for labs, and all of it is taken.');
    expect(show(check({ others: { ...others, fitsAfter: null } }))).toContain('and there is room for both.');
  });

  it('names the limit that stops the others', () => {
    expect(show(check({ fits: 10, limit: 'Labs', limitCount: 10 }))).toContain('This server runs at most 10 labs at the same time.');
    expect(show(check({ fits: 1, limit: 'Desktops', limitCount: 9, hasDesktop: true }))).toContain('1 of 26 students fitsThis server runs at most 9 Kali at the same time.');
    expect(show(check({ fits: 5, limit: 'Memory', neededMb: 40_960 }))).toContain('They need about 40.0 GB, and the labs of this server may use 16.0 GB.');
  });

  it('turns Kali off and on again', () => {
    const changes: boolean[] = [];
    show(check({ fits: 5, limit: 'Memory', hasDesktop: true, fitsWithoutKali: true }));
    fixture.componentInstance.desktopChanged.subscribe((on) => changes.push(on));
    const button = () => page.querySelector<HTMLButtonElement>('.text-btn')!;
    expect(button().textContent!.trim()).toBe('Turn Kali off, then all 26 fit');
    button().click();
    fixture.componentRef.setInput('check', check());
    fixture.detectChanges();
    expect(button().textContent).toBe('Turn Kali on for everybody');
    button().click();
    expect(changes).toEqual([false, true]);

    show(check());
    expect(button()).toBeNull();
    show(check(), true);
    expect(button()).not.toBeNull();
  });

  it('says what the key may answer at most, and changes it', () => {
    const key = { works: true, models: ['small'], rooms: ['Seven Locks', 'Rubber Stamp'], answersEach: 100 };
    const text = show(check({ ai: { hasOllama: true, models: [], neededMb: 0, cardMb: null, key } }));
    expect(text).toContain('At most 2,600 answers for the whole class');
    expect(text).toContain('2 rooms answer through your API key, with small.');
    expect(open()).toBe('Start session');
    let each = 0;
    fixture.componentInstance.answersChanged.subscribe((value) => (each = value));
    page.querySelector<HTMLElement>('[aria-label="20 answers less"]')!.click();
    expect(each).toBe(80);
  });

  it('shows what cannot start, and still opens', () => {
    const ai = { hasOllama: false, neededMb: 0, cardMb: null, models: [{ name: 'q:9b', isHere: false, neededMb: null, rooms: ['Seven Locks'] }] };
    const text = show(check({ missingRooms: ['Back Room'], ai }));
    expect(text).toContain('They cannot start here: Back Room.');
    expect(text).toContain('Ollama does not answer');
    expect(open()).toBe('Start it anyway');
    expect(show(check({ studentCount: 0, fits: 0 }))).toContain('The group has no students yet');
    show(null);
    expect(open()).toBe('Start session');
  });
});

import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { StoreRoomDetail } from '../../core/api/store.model';
import { StoreRoomPage, stepsOf } from './store-room';

const machine = (name: string, behind: string | null = null) => ({ name, behind, memoryMb: null });
const room = (change: Partial<StoreRoomDetail> = {}): StoreRoomDetail => ({
  slug: 'long', title: 'Long', description: 'One.\n\nTwo.', author: 'pwnlabs', category: 'Pivoting', difficulty: 'Hard', points: 60, version: 1,
  hasImage: false, state: 'Available', roomSlug: null, resources: { memoryMb: 156, maxMemoryMb: 640, maxCpu: 2.5 },
  flags: [{ title: 'The end', hint: 'h' }], machines: [machine('one'), machine('two', 'one')], ai: null, ...change,
});

describe('StoreRoomPage', () => {
  let http: HttpTestingController;

  function open(answer: StoreRoomDetail) {
    const fixture = TestBed.createComponent(StoreRoomPage);
    http.expectOne('/api/v1/store/long').flush(answer);
    http.expectOne('/api/v1/server').flush({ memoryMb: 32768, labLimit: 10, desktopLimit: 6, desktopMemoryMb: 1300, desktopMaxMemoryMb: 2048, labsEach: 1 });
    fixture.detectChanges();
    return { fixture, page: fixture.nativeElement as HTMLElement };
  }

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]),
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ slug: 'long' }) } } }],
    });
    http = TestBed.inject(HttpTestingController);
  });

  it('puts the machines in the order they are reached', () => {
    expect(stepsOf([machine('c', 'a'), machine('a'), machine('b'), machine('d', 'c')])).toEqual([['a', 'b'], ['c'], ['d']]);
    expect(stepsOf([machine('lost', 'nobody')])).toEqual([]);
  });

  it('says how many students fit, again for every change', () => {
    const { fixture, page } = open(room());
    expect(page.querySelector('.verdict')!.textContent).toBe('10 of 30 students fit');
    expect(page.querySelectorAll('.seats .solved').length).toBe(10);

    const students = page.querySelector<HTMLInputElement>('input[type=number]')!;
    students.value = '8';
    students.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    expect(page.querySelector('.verdict')!.textContent).toBe('All 8 students fit');
  });

  it('asks about Kali only for a room that needs it', () => {
    expect(open(room()).page.querySelector('.class [type=checkbox]')).toBeNull();
    const { fixture, page } = open(room({ needsKali: true }));
    page.querySelector<HTMLInputElement>('.class [type=checkbox]')!.click();
    fixture.detectChanges();
    expect(page.querySelector('.verdict')!.textContent).toBe('6 of 30 students fit');
  });

  it('does not name the flags that a room hides', () => {
    const { page } = open(room({ hiddenFlags: true, flags: [{ title: 'Stored XSS', hint: '' }, { title: 'SSRF', hint: '' }] }));
    expect(page.querySelectorAll('app-hidden-flags .cell').length).toBe(2);
    expect(page.textContent).not.toContain('Stored XSS');
  });

  it('says when a room has root in its lab', () => {
    expect(open(room()).page.textContent).not.toContain('Root inside the lab');
    expect(open(room({ needsRoot: true })).page.querySelector('.takes')!.textContent).toContain('Root inside the lab');
  });

  it('draws the machines only when there are several', () => {
    expect(open(room()).page.querySelectorAll('.own .machine').length).toBe(3);
    TestBed.resetTestingModule();
  });

  it('brings the AI model with the room, but not Ollama', () => {
    const ai = { model: 'qwen3.5:9b', hasOllama: true, isHere: false, sizeMb: 6247 };
    expect(open(room({ usesAi: true, ai })).page.querySelector('.do .btn-primary')!.textContent!.trim()).toBe('Install with its model, 6.1 GB');
    TestBed.resetTestingModule();
  });

  it('says how to get Ollama', () => {
    const { page } = open(room({ usesAi: true, ai: { model: 'qwen3.5:9b', hasOllama: false, isHere: false, sizeMb: null } }));
    expect(page.querySelector('.needs')!.textContent).toContain('needs Ollama first');
    expect(page.textContent).toContain('Check again');
    expect(page.querySelector('.do .btn-primary')!.textContent!.trim()).toBe('Install');
  });

  it('offers an update next to the version that works', () => {
    const { page } = open(room({ state: 'Update', roomSlug: 'long' }));
    expect(page.querySelector('.do .btn-primary')!.textContent!.trim()).toBe('Update');
    expect([...page.querySelectorAll('.do a')].map((a) => a.getAttribute('href'))).toEqual(['/sessions/new?room=long', '/rooms/long']);
  });
});

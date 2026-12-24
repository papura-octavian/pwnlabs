import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { BehaviorSubject } from 'rxjs';
import { guideLink } from '../../core/guide-link';
import { routes } from '../../app.routes';
import { Guide } from './guide';
import { GuideTopic } from './guide-topic/guide-topic';
import { ALL_TOPICS, findTopics } from './topics';

describe('Guide', () => {
  let page: HTMLElement;
  let fixture: ComponentFixture<Guide>;

  function open(reducedMotion = false): void {
    vi.useFakeTimers();
    vi.stubGlobal('matchMedia', () => ({ matches: reducedMotion }));
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    fixture = TestBed.createComponent(Guide);
    fixture.detectChanges();
    page = fixture.nativeElement;
  }
  const steps = () => [...page.querySelectorAll<HTMLButtonElement>('app-guide-steps li button')];
  const current = () => steps().findIndex((b) => b.getAttribute('aria-expanded') === 'true');
  const wait = (ms: number) => {
    vi.advanceTimersByTime(ms);
    fixture.detectChanges();
  };

  afterEach(() => {
    fixture?.destroy();
    vi.useRealTimers();
    vi.unstubAllGlobals();
  });

  it('plays the first lesson once', () => {
    open();
    expect(current()).toBe(0);
    wait(7000);
    expect(current()).toBe(1);
    expect(page.querySelector('.stage')!.textContent).toContain('KFT-9WM');
    wait(7000 * 10);
    expect(current()).toBe(4);
    expect(page.querySelector('.walk')).toBeNull();
  });

  it('stops at the step that was pressed, and does not move by itself with reduced motion', () => {
    open();
    steps()[3].click();
    wait(20_000);
    expect(current()).toBe(3);
    TestBed.resetTestingModule();
    open(true);
    wait(20_000);
    expect(current()).toBe(0);
  });

  it('searches everything a topic says', () => {
    open();
    const search = page.querySelector<HTMLInputElement>('.search')!;
    const type = (text: string) => {
      search.value = text;
      search.dispatchEvent(new Event('input'));
      fixture.detectChanges();
      return [...page.querySelectorAll('.groups strong')].map((e) => e.textContent);
    };
    expect(type('csv')).toContain('Keep the results');
    expect(page.querySelector('app-guide-steps')).toBeNull();
    expect(type('ollama MODEL')).toContain('Set up the AI rooms');
    expect(type('zebra')).toEqual([]);
    expect(page.textContent).toContain('The guide has nothing about that');
  });
});

describe('the topics', () => {
  it('have names of their own and links that exist', () => {
    expect(new Set(ALL_TOPICS.map((topic) => topic.slug)).size).toBe(ALL_TOPICS.length);
    expect(findTopics('').flatMap((group) => group.topics).length).toBe(ALL_TOPICS.length);
    const paths = routes.map((route) => '/' + route.path);
    for (const { link } of ALL_TOPICS) {
      expect(link ? paths : ['/none']).toContain(link?.path ?? '/none');
    }
  });

  it('open from the page the teacher is on', () => {
    const slugs = ALL_TOPICS.map((topic) => `/guide/${topic.slug}`);
    for (const url of ['/groups/1', '/sessions/new?room=a', '/sessions/1', '/rooms', '/store/shop', '/server']) {
      expect(slugs).toContain(guideLink(url));
    }
    expect(guideLink('/sessions/1')).toBe('/guide/board');
    expect(guideLink('/sessions')).toBe('/guide');
    expect(guideLink('/labs')).toBe('/guide');
  });
});

describe('GuideTopic', () => {
  it('shows a topic, the next one, and lights one kind of block', () => {
    const params = new BehaviorSubject(convertToParamMap({ topic: 'board' }));
    TestBed.configureTestingModule({ providers: [provideRouter([]), { provide: ActivatedRoute, useValue: { paramMap: params } }] });
    const fixture = TestBed.createComponent(GuideTopic);
    fixture.detectChanges();
    const page: HTMLElement = fixture.nativeElement;
    expect(page.querySelector('h1')!.textContent).toBe('Read the board');
    expect(page.querySelector('nav [aria-current]')!.textContent).toBe('Read the board');
    expect(page.querySelector('.after .text-btn')!.textContent).toBe('Next: Help the class');

    [...page.querySelectorAll<HTMLButtonElement>('.keys button')].find((b) => b.textContent!.includes('Striped'))!.click();
    fixture.detectChanges();
    expect(page.querySelectorAll('.board .cell:not(.dim)').length).toBe(1);

    params.next(convertToParamMap({ topic: 'problems' }));
    fixture.detectChanges();
    expect(page.querySelector('h1')!.textContent).toBe('When something does not work');
    expect(page.querySelector('app-guide-board')).toBeNull();
    expect(page.querySelector('.after .text-btn')).toBeNull();

    params.next(convertToParamMap({ topic: 'nothing' }));
    fixture.detectChanges();
    expect(page.querySelector('h1')!.textContent).toContain('no such page');
  });
});

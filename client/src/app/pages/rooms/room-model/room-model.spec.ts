import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { RoomModels } from '../../../core/api/room.model';
import { RoomsApi } from '../../../core/api/rooms-api';
import { RoomModel } from './room-model';

const state = (change: Partial<RoomModels> = {}): RoomModels => ({
  current: 'q:9b', withKey: false, passed: null, hasOllama: true, test: null,
  choices: [
    { name: 'q:4b', isTested: false, withKey: false, isHere: false, sizeMb: 3170 },
    { name: 'q:9b', isTested: true, withKey: false, isHere: true, sizeMb: 6247 },
    { name: 'q:27b', isTested: false, withKey: false, isHere: true, sizeMb: 16920 },
  ],
  ...change,
});
const failed = (model: string) => ({ model, withKey: false, status: 'Failed' as const, text: `The room could not be solved with ${model}.`, log: 'said no' });

describe('RoomModel', () => {
  let fixture: ComponentFixture<RoomModel>;
  let page: HTMLElement;
  const api = { getModel: vi.fn(), changeModel: vi.fn(() => of(undefined)), keepModel: vi.fn(() => of(undefined)) };

  function open(...answers: RoomModels[]) {
    vi.clearAllMocks();
    api.getModel.mockReset();
    answers.forEach((answer) => api.getModel.mockReturnValueOnce(of(answer)));
    TestBed.configureTestingModule({ providers: [provideRouter([]), { provide: RoomsApi, useValue: api }] });
    fixture = TestBed.createComponent(RoomModel);
    fixture.componentRef.setInput('slug', 'locks');
    fixture.detectChanges();
    page = fixture.nativeElement;
  }
  const button = (text: string) => [...page.querySelectorAll('button')].find((b) => b.textContent!.trim() === text);
  const press = (text: string) => {
    button(text)!.click();
    fixture.detectChanges();
  };
  const pick = (index: number) => {
    const radio = page.querySelectorAll<HTMLInputElement>('input[type=radio]')[index];
    radio.checked = true;
    radio.dispatchEvent(new Event('change'));
    fixture.detectChanges();
  };

  beforeEach(() => vi.useFakeTimers());
  afterEach(() => vi.useRealTimers());

  it('says which model the room uses and offers the others', () => {
    open(state());
    expect(page.querySelector('.now')!.textContent).toContain('q:9b, the one it was tested with');
    expect(page.querySelector('.fold')!.classList).not.toContain('open');
    press('Change');
    expect([...page.querySelectorAll('.choices .muted')].map((e) => e.textContent)).toEqual(['3.1 GB to download', 'On this server', 'On this server']);
    expect(page.querySelector('.answer button')).toBeNull();
    pick(0);
    expect(button('Download it and test the room')).toBeDefined();
    pick(2);
    expect(button('Use it and test the room')).toBeDefined();
  });

  it('watches the test and says when the model is in use', () => {
    const test = { model: 'q:27b', withKey: false, status: 'Running' as const, text: 'pwnlabs is solving the room with q:27b.', log: null };
    open(state(), state({ test }), state({ current: 'q:27b', passed: true }));
    press('Change');
    pick(2);
    press('Use it and test the room');
    expect(api.changeModel).toHaveBeenCalledWith('locks', 'q:27b', false, false);
    expect(page.querySelector('.work')!.textContent).toContain('Until it passes, your labs use q:9b.');

    vi.advanceTimersByTime(2000);
    fixture.detectChanges();
    expect(page.querySelector('.success')!.textContent).toBe('Solved. New labs of this room use q:27b.');
    expect(page.querySelector('.now')!.textContent).toContain('q:27b, your choice');
    vi.advanceTimersByTime(10_000);
    expect(api.getModel).toHaveBeenCalledTimes(3);
  });

  it('asks what to do with a model that failed', () => {
    open(state({ test: failed('q:27b') }), state({ current: 'q:27b', passed: false }));
    expect(page.querySelector('.fold')!.classList).toContain('open');
    expect(page.querySelector('[role=alert]')!.textContent).toContain('It still uses q:9b.');
    press('Log');
    expect(page.querySelector('pre')!.textContent).toBe('said no');
    press('Use it anyway');
    expect(api.changeModel).toHaveBeenCalledWith('locks', 'q:27b', false, true);
    expect(page.querySelector('.now')!.textContent).toContain('your choice, the test did not pass');
  });

  it('cannot use a model whose download failed', () => {
    open(state({ test: failed('q:4b') }), state());
    expect(button('Use it anyway')).toBeUndefined();
    expect(button('Try again')).toBeDefined();
    press('Keep the old one');
    expect(api.keepModel).toHaveBeenCalledWith('locks');
    expect(page.querySelector('.answer')!.textContent!.trim()).toBe('');
  });

  it('offers to download the model when it is missing, and nothing without Ollama', () => {
    open(state({ choices: [{ name: 'q:9b', isTested: true, withKey: false, isHere: false, sizeMb: 6247 }] }), state());
    press('Download it');
    expect(api.changeModel).toHaveBeenCalledWith('locks', 'q:9b', false, false);

    TestBed.resetTestingModule();
    open(state({ hasOllama: false }));
    expect(page.textContent).toContain('does not answer on this server');
    expect(button('Change')).toBeUndefined();
  });

  it('offers the model of the key next to the ones of the server', () => {
    const own = { name: 'q:9b', isTested: false, withKey: true, isHere: true, sizeMb: null };
    const choices = [...state().choices, own];
    const test = { model: 'q:9b', withKey: true, status: 'Running' as const, text: 'Waiting for its turn.', log: null };
    open(state({ choices }), state({ choices, test }), state({ choices, withKey: true, passed: true }));
    press('Change');
    expect([...page.querySelectorAll('.choices > p')].map((p) => p.textContent)).toEqual(['On the server', 'With your API key']);
    pick(3);
    expect(page.textContent).toContain('Costs you money for each answer');
    press('Use it and test the room');
    expect(api.changeModel).toHaveBeenCalledWith('locks', 'q:9b', true, false);
    expect(page.querySelector('.work')!.textContent).toContain('Until it passes, your labs use q:9b.');
    vi.advanceTimersByTime(2000);
    fixture.detectChanges();
    expect(page.querySelector('.now')!.textContent).toContain('q:9b, your API key');
    expect(page.querySelector('.success')!.textContent).toContain('Solved.');

    // The key still works when Ollama does not.
    TestBed.resetTestingModule();
    open(state({ choices, withKey: true, passed: true, hasOllama: false }));
    expect(page.querySelector('.error')).toBeNull();
    press('Change');
    expect(page.querySelectorAll('input[type=radio]').length).toBe(1);
  });

  it('shows why the server refused', () => {
    open(state());
    press('Change');
    pick(2);
    api.changeModel.mockReturnValueOnce(throwError(() => ({ error: { detail: 'Wait until the other model is tested.' } })) as never);
    press('Use it and test the room');
    expect(page.textContent).toContain('Wait until the other model is tested.');
    expect(button('Use it and test the room')!.disabled).toBe(false);
  });
});

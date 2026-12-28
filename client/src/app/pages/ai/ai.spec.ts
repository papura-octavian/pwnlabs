import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { AiApi } from '../../core/api/ai-api';
import { SavedAiKey, TeacherAi, TeacherAiRoom } from '../../core/api/ai.model';
import { Ai } from './ai';

const room = (title: string, change: Partial<TeacherAiRoom> = {}): TeacherAiRoom =>
  ({ slug: title.toLowerCase(), title, model: 'q:9b', withKey: false, passed: null, test: null, ...change });
const withKey = { model: 'small', withKey: true, passed: true };
const test = (status: 'Running' | 'Failed', text: string) => ({ model: 'small', withKey: true, status, text, log: null });
const key = (change: Partial<SavedAiKey> = {}): SavedAiKey => ({
  address: 'https://api.company.example/v1', host: 'api.company.example', ending: '4f2a', works: true, model: 'small', answersEach: 100, answersLately: 412, ...change,
});
const state = (change: Partial<TeacherAi> = {}): TeacherAi => ({ largestClass: 26, key: null, rooms: [room('Honey'), room('Locks')], ...change });

describe('Ai', () => {
  let fixture: ComponentFixture<Ai>;
  let page: HTMLElement;
  const api = { get: vi.fn(), check: vi.fn(), save: vi.fn(), remove: vi.fn(), useServer: vi.fn() };

  function open(...answers: TeacherAi[]) {
    vi.resetAllMocks();
    answers.slice(0, -1).forEach((answer) => api.get.mockReturnValueOnce(of(answer)));
    api.get.mockReturnValue(of(answers.at(-1)));
    api.check.mockReturnValue(of(['big', 'small']));
    [api.save, api.remove, api.useServer].forEach((call) => call.mockReturnValue(of(undefined)));
    TestBed.configureTestingModule({ providers: [provideRouter([]), { provide: AiApi, useValue: api }] });
    fixture = TestBed.createComponent(Ai);
    page = fixture.nativeElement;
    fixture.detectChanges();
  }
  const text = () => page.textContent!.replace(/\s+/g, ' ');
  const button = (name: string) => [...page.querySelectorAll('button')].find((b) => b.textContent!.trim() === name)!;
  const press = (name: string) => {
    button(name).click();
    fixture.detectChanges();
  };
  const type = (id: string, value: string) => {
    const field = page.querySelector<HTMLInputElement>(`#${id}`)!;
    field.value = value;
    field.dispatchEvent(new Event(id === 'model' ? 'change' : 'input'));
    fixture.detectChanges();
  };
  const states = () => [...page.querySelectorAll('li')].map((li) => li.textContent!.trim());

  beforeEach(() => vi.useFakeTimers());
  afterEach(() => vi.useRealTimers());

  it('starts with the server, and asks for a key of any company', () => {
    open(state(), state({ key: key(), rooms: [room('Honey', { test: test('Running', 'pwnlabs is solving the room with small.') }), room('Locks', { test: test('Running', 'Waiting for its turn.') })] }));
    expect(text()).toContain('In 2 of your rooms students talk to an AI.');
    expect(text()).toContain('All of them use the server now.');
    expect(button('Use the server for all 2 rooms')).toBeUndefined();

    press('Your own API key');
    expect(button('Check the key').disabled).toBe(true);
    expect(page.querySelector('#model')).toBeNull();
    type('address', 'https://api.company.example/v1');
    type('key', ' typed ');
    expect(text()).toContain('goes to api.company.example.');
    press('Check the key');
    expect(api.check).toHaveBeenCalledWith({ address: 'https://api.company.example/v1', key: 'typed' });
    expect(text()).toContain('The key works. Choose a model and save.');

    type('model', 'small');
    page.querySelector<HTMLButtonElement>('[aria-label="20 answers more"]')!.click();
    fixture.detectChanges();
    expect(text()).toContain('In a class of 26 that is at most 3,120 answers in a session.');
    press('Save and test the rooms');
    expect(api.save).toHaveBeenCalledWith({ address: 'https://api.company.example/v1', key: 'typed', model: 'small', answersEach: 120, testRooms: true });
    expect(text()).toContain('API key for api.company.example, ends in 4f2a');
    expect(text()).toContain('Testing them with small. You can leave this page.');
    expect(states()).toEqual(['Honeyq:9b, the serverTesting', 'Locksq:9b, the serverWaits']);
    expect(page.innerHTML).not.toContain('typed');
  });

  it('says why a key is not accepted, and forgets a check when something changes', () => {
    open(state());
    press('Your own API key');
    type('address', 'https://api.company.example/v1');
    type('key', 'typed');
    api.check.mockReturnValueOnce(throwError(() => ({ error: { detail: 'The key is not accepted at this address.' } })));
    press('Check the key');
    expect(page.querySelector('.says.error')!.textContent).toBe('The key is not accepted at this address.');
    press('Check the key');
    expect(page.querySelector('#model')).not.toBeNull();
    type('address', 'http://x');
    expect(page.querySelector('#model')).toBeNull();
    expect(button('Check the key').disabled).toBe(true);
  });

  it('follows the tests until the last one is over', () => {
    const running = state({ key: key(), rooms: [room('Honey', withKey), room('Locks', { test: test('Running', 'x') })] });
    open(running, running, state({ key: key(), rooms: [room('Honey', withKey), room('Locks', { test: test('Failed', 'It could not be solved.') })] }));
    expect(button('Save')).toBeUndefined();
    vi.advanceTimersByTime(3000);
    vi.advanceTimersByTime(3000);
    fixture.detectChanges();
    expect(states()).toEqual(['Honeysmall, your keyWorks', 'Locksq:9b, the serverNot solved with it']);
    expect(text()).toContain('1 uses your key, one stays on the server.');
    expect(button('Save and test the rooms')).toBeUndefined();
    vi.advanceTimersByTime(30_000);
    expect(api.get).toHaveBeenCalledTimes(3);
  });

  it('saves another limit without testing, and another model with it', () => {
    open(state({ key: key(), rooms: [room('Honey', withKey)] }));
    expect(api.check).toHaveBeenCalledWith({ address: 'https://api.company.example/v1', key: null });
    expect(text()).toContain('412 answers in the last 30 days');
    page.querySelector<HTMLButtonElement>('[aria-label="20 answers less"]')!.click();
    fixture.detectChanges();
    press('Save');
    expect(api.save).toHaveBeenCalledWith({ address: 'https://api.company.example/v1', key: null, model: 'small', answersEach: 80, testRooms: false });
    type('model', 'big');
    expect(button('Save and test the rooms')).toBeDefined();
  });

  it('removes the key after a question, or only stops using it', () => {
    open(state({ key: key(), rooms: [room('Honey', withKey)] }));
    press('Remove the key');
    press('Keep it');
    expect(page.querySelector('[role=alertdialog]')).toBeNull();
    press('The server');
    press('Use the server for this room');
    expect(api.useServer).toHaveBeenCalled();
    press('Your own API key');
    press('Remove the key');
    press('Remove key');
    expect(api.remove).toHaveBeenCalled();
    expect(button('The server').getAttribute('aria-pressed')).toBe('true');
  });

  it('asks again for a key the server cannot read', () => {
    open(state({ key: key({ works: false }) }));
    expect(text()).toContain('pwnlabs cannot read this key any more. Put it in again.');
    expect(page.querySelector<HTMLInputElement>('#address')!.value).toBe('https://api.company.example/v1');
    expect(button('Remove the key')).toBeUndefined();
  });

  it('has a word for a teacher without such rooms', () => {
    open(state({ rooms: [], largestClass: 0 }));
    expect(text()).toContain('You have no rooms with an AI in them yet.');
    expect(page.querySelector('aside')).toBeNull();
  });
});

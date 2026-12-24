import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { MyRooms } from './my-rooms';
import { MyRoom } from '../../core/api/my-room.model';

const URL = '/api/v1/my-rooms';
const room = (change: Partial<MyRoom>): MyRoom => ({
  slug: 'invoices-abc', title: 'Invoices', status: 'Ready', verification: 'NotTested', hasSolver: false, usable: true, log: '', ...change,
});

describe('MyRooms', () => {
  let http: HttpTestingController;

  function open(rooms: MyRoom[]) {
    const fixture = TestBed.createComponent(MyRooms);
    http.expectOne(URL).flush(rooms);
    http.expectOne(`${URL}/store`).flush([]);
    fixture.detectChanges();
    return { fixture, page: fixture.nativeElement as HTMLElement };
  }

  beforeEach(() => {
    vi.useFakeTimers();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])] });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => vi.useRealTimers());

  it('asks again while a room is being built, and stops when it is ready', () => {
    const { fixture, page } = open([room({ status: 'Building' })]);
    expect(page.textContent).toContain('Building and testing');

    vi.advanceTimersByTime(2000);
    http.expectOne(URL).flush([room({ verification: 'Automatic' })]);
    fixture.detectChanges();
    expect(page.textContent).toContain('Verified automatically');

    vi.advanceTimersByTime(10000);
    http.expectNone(URL);
  });

  it('says that the old version is in use when a new one failed', () => {
    const { page } = open([room({ status: 'Failed', verification: 'Manual' })]);
    expect(page.textContent).toContain('the old version is in use');
  });

  it('opens the log of a room under it, and several at once', () => {
    const { fixture, page } = open([room({ log: 'first' }), room({ slug: 'b', title: 'B', log: 'second' })]);
    const logs = () => [...page.querySelectorAll<HTMLButtonElement>('button[aria-expanded]')];
    const opened = () => [...page.querySelectorAll('.fold.open pre')].map((log) => log.textContent);
    expect(opened()).toEqual([]);

    logs().forEach((button) => button.click());
    fixture.detectChanges();
    expect(opened()).toEqual(['first', 'second']);

    logs()[0].click();
    fixture.detectChanges();
    expect(opened()).toEqual(['second']);
  });

  it('deletes a room only after the question', () => {
    const { fixture, page } = open([room({})]);
    page.querySelector<HTMLButtonElement>('.text-btn.danger')!.click();
    fixture.detectChanges();
    expect(page.querySelector('.fold.open .ask')?.textContent).toContain('Delete Invoices?');
    http.expectNone({ method: 'DELETE', url: `${URL}/invoices-abc` });

    page.querySelector<HTMLButtonElement>('.fold.open .btn-danger')!.click();
    http.expectOne({ method: 'DELETE', url: `${URL}/invoices-abc` });
  });

  it('shows why an upload was refused', () => {
    const { fixture, page } = open([]);
    const input = page.querySelector('input[type=file]') as HTMLInputElement;
    Object.defineProperty(input, 'files', { value: [new File(['x'], 'room.zip')] });
    input.dispatchEvent(new Event('change'));
    http.expectOne({ method: 'POST', url: URL }).flush({ detail: 'The zip has no Dockerfile.' }, { status: 409, statusText: 'Conflict' });
    fixture.detectChanges();
    expect(page.querySelector('.error')?.textContent).toContain('The zip has no Dockerfile.');
  });
});

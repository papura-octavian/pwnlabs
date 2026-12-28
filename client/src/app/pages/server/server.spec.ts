import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { ServerApi } from '../../core/api/server-api';
import { ServerDetails, TeacherAccounts } from '../../core/api/server.model';
import { Server } from './server';

function details(change: Partial<ServerDetails> = {}): ServerDetails {
  return {
    isOwner: true, ownerName: 'Maria Ionescu', totalMemoryMb: 15803, computerMemoryMb: 32395, processors: 24,
    card: { name: 'NVIDIA GeForce RTX 3060 Ti', memoryMb: 8192 }, freeDiskMb: 200_000, minFreeDiskMb: 5120, memoryMb: 13312,
    studentMb: 171, desktopMb: 1300, labsEach: 1,
    heaviestRooms: [{ title: 'Guestbook', memoryMb: 171 }, { title: 'Corridor', memoryMb: 156 }, { title: null, memoryMb: 112 }], mostLabs: 100, mostDesktops: 100, labLimit: null, desktopLimit: null,
    use: { labs: 0, desktops: 0, memoryMb: 0 },
    ai: { missing: [], models: [{ name: 'a:9b', sizeMb: 6000, needsMb: 6900, rooms: 7 }, { name: 'b:27b', sizeMb: 17_000, needsMb: 19_000, rooms: 0 }] },
    aiComputer: null, ...change,
  };
}

const people: TeacherAccounts = {
  teachers: [
    { id: 'm', name: 'Maria Ionescu', email: 'm@school.example', isOwner: true, lastLoginAt: new Date().toISOString(), isClosed: false },
    { id: 'a', name: 'Andrei Pop', email: 'a@school.example', isOwner: false, lastLoginAt: null, isClosed: false },
  ],
  invitations: [{ id: 'i', name: 'Elena Dumitru', expiresAt: '2026-12-31T10:00:00Z' }],
};

describe('Server', () => {
  let fixture: ComponentFixture<Server>;
  let page: HTMLElement;
  const api = {
    getDetails: vi.fn(), save: vi.fn(() => of(undefined)), removeModel: vi.fn(() => of(undefined)), getTeachers: vi.fn(() => of(people)),
    changeTeacher: vi.fn(() => of(undefined)), invite: vi.fn(), cancelInvitation: vi.fn(() => of(undefined)),
    tryComputer: vi.fn(), useComputer: vi.fn(() => of(undefined)), useThisServer: vi.fn(() => of(undefined)),
  };

  async function open(server = details()): Promise<void> {
    vi.clearAllMocks();
    api.getDetails.mockReturnValue(of(server));
    TestBed.configureTestingModule({ imports: [Server], providers: [{ provide: ServerApi, useValue: api }] });
    fixture = TestBed.createComponent(Server);
    page = fixture.nativeElement;
    await fixture.whenStable();
  }

  const button = (text: string, inside: ParentNode = page) =>
    [...inside.querySelectorAll('button')].find((b) => b.textContent?.trim().startsWith(text))!;

  async function press(target: HTMLButtonElement): Promise<void> {
    target.click();
    await fixture.whenStable();
  }

  it('says what it found and what fits, without asking anything', async () => {
    await open();
    expect(page.querySelector('.found')?.textContent).toBe(
      'pwnlabs found 15.4 GB of memory (RAM), 24 processor cores and an NVIDIA GeForce RTX 3060 Ti with 8 GB.');
    expect(page.textContent).toContain('This computer has 31.6 GB, but Docker gives the labs only 15.4 GB');
    expect([...page.querySelectorAll('.students')].map((s) => s.textContent)).toEqual(['77 students', '9 students']);
    expect(button('Save')).toBeUndefined();
  });

  it('counts again while the bar moves, and saves only when asked', async () => {
    await open();
    const bar = page.querySelector<HTMLInputElement>('#memory')!;
    bar.value = '6';
    bar.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    expect(page.querySelector('.students')?.textContent).toBe('35 students');
    expect(api.save).not.toHaveBeenCalled();

    await press(button('Save'));
    expect(api.save).toHaveBeenCalledWith({ memoryMb: 6144, labLimit: null, desktopLimit: null, labsEach: 1 });
    expect(page.textContent).toContain('Saved. New labs follow it.');
  });

  it('lets the owner set the numbers and says when they do not fit', async () => {
    await open();
    await press(button('Set them myself'));
    const kali = page.querySelectorAll<HTMLInputElement>('.own input')[1];
    expect(kali.value).toBe('9');
    kali.value = '20';
    kali.dispatchEvent(new Event('change'));
    await fixture.whenStable();
    expect(page.querySelector('.own .error')?.textContent).toContain('9 fit');
    expect(page.querySelectorAll('.seats .copied').length).toBe(11);
  });

  it('counts the worst case when the owner lets a student keep more labs open', async () => {
    await open();
    expect(button('-').disabled).toBe(true);
    expect(page.querySelector('.counted')?.textContent).toContain('the heaviest room open, Guestbook 171 MB');

    await press(button('+'));
    await press(button('+'));
    expect(page.querySelector('.each output')?.textContent).toBe('3');
    expect([...page.querySelectorAll('.students')].map((s) => s.textContent)).toEqual(['30 students', '7 students']);
    expect(page.querySelector('.counted')?.textContent).toContain(
      'the 3 heaviest rooms open at once: Guestbook 171 MB, Corridor 156 MB and a room of another teacher 112 MB. Together 439 MB for each student.');

    await press(button('Save'));
    expect(api.save).toHaveBeenCalledWith({ memoryMb: 13312, labLimit: null, desktopLimit: null, labsEach: 3 });
  });

  it('is only to look at for the other teachers', async () => {
    await open(details({ isOwner: false }));
    expect(page.textContent).toContain('Maria Ionescu is the owner of this server');
    expect(page.querySelectorAll('button, input').length).toBe(0);
    expect(api.getTeachers).not.toHaveBeenCalled();
  });

  it('removes a model no room uses, after a question', async () => {
    await open();
    expect(page.textContent).toContain('Used by 7 rooms');
    await press(button('Remove, frees 16.6 GB'));
    expect(api.removeModel).not.toHaveBeenCalled();
    await press(button('Remove model'));
    expect(api.removeModel).toHaveBeenCalledWith('b:27b');
  });

  it('uses the models of another computer once it answered', async () => {
    const ask = async (address: string) => {
      const field = page.querySelector<HTMLInputElement>('app-ai-models input')!;
      field.value = address;
      field.dispatchEvent(new Event('input'));
      await fixture.whenStable();
      await press(button('Try it'));
    };
    await open();
    await press(button('On another computer'));
    api.tryComputer.mockReturnValueOnce(throwError(() => ({ error: { detail: 'Nothing answers at this address.' } })));
    await ask('http://big-pc:1');
    expect(page.querySelector('.says')!.textContent).toBe('Nothing answers at this address.');
    expect(button('Use this computer')).toBeUndefined();

    api.tryComputer.mockReturnValue(of({ program: 'Ollama', models: ['a:9b', 'c:27b'] }));
    await ask(' http://big-pc:11434 ');
    expect(page.querySelector('.says')!.textContent).toBe('Ollama answers, and it has 2 models.');
    api.getDetails.mockReturnValue(of(details({ aiComputer: { address: 'http://big-pc:11434', host: 'big-pc' } })));
    await press(button('Use this computer'));
    expect(api.useComputer).toHaveBeenCalledWith({ address: 'http://big-pc:11434', key: null });
    expect(page.querySelector('.says')!.textContent).toBe('The AI rooms use this computer now.');
    expect(page.textContent).toContain('pwnlabs does not change anything there');
    expect(page.textContent).not.toContain('of graphics memory');
    expect(button('Remove, frees')).toBeUndefined();

    api.getDetails.mockReturnValue(of(details()));
    await press(button('On this server'));
    await press(button('Use the models of this server again'));
    expect(api.useThisServer).toHaveBeenCalled();
    expect(page.textContent).toContain('of graphics memory');
  });

  it('says when the models in use do not fit the card together, and which one is missing', async () => {
    await open(details({ ai: { missing: ['c:4b'], models: [{ name: 'a:9b', sizeMb: 6000, needsMb: 6900, rooms: 6 }, { name: 'd:4b', sizeMb: 3000, needsMb: 3450, rooms: 1 }] } }));
    expect(page.textContent).toContain('Together they need about 10.1 GB, more than the 8 GB of the card');
    expect(page.textContent).toContain('Rooms need c:4b, which is not on the server');
    expect(page.querySelectorAll('app-ai-models .bar i').length).toBe(2);
  });

  it('works without Ollama and warns about a full disk', async () => {
    await open(details({ ai: null, card: null, freeDiskMb: 2048 }));
    expect(page.textContent).toContain('Ollama does not answer');
    expect(page.textContent).toContain('Only 2 GB are free on the disk');
  });

  it('shows the link of an invitation once it is made', async () => {
    await open();
    api.invite.mockReturnValue(of({ id: 'r', name: 'Radu Marin', expiresAt: '2026-12-31T10:00:00Z', token: 'h7kq-29xw' }));
    await press(button('Invite a teacher'));
    page.querySelector<HTMLInputElement>('form input')!.value = ' Radu Marin ';
    page.querySelector('form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    expect(api.invite).toHaveBeenCalledWith('Radu Marin');
    expect(page.querySelector('.link')?.textContent).toBe(`${location.origin}/invite/h7kq-29xw`);
  });

  it('closes an account only after a question, and never that of the owner', async () => {
    await open();
    const rows = [...page.querySelectorAll('.person')];
    expect(rows.map((r) => r.querySelector('button')?.textContent?.trim())).toEqual([undefined, 'More', 'Cancel']);
    await press(button('More', rows[1]));
    await press(button('Close the account', rows[1]));
    expect(api.changeTeacher).not.toHaveBeenCalled();
    await press(button('Close account', rows[1]));
    expect(api.changeTeacher).toHaveBeenCalledWith('a', 'close');
  });
});

import { Component, DestroyRef, OnInit, computed, inject, input, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { RouterLink } from '@angular/router';
import { Observable } from 'rxjs';
import { ModelChoice, RoomModels } from '../../../core/api/room.model';
import { RoomsApi } from '../../../core/api/rooms-api';
import { gigabytes } from '../../../shared/room-memory';

const REFRESH_MS = 2000;

// The server and the key can have a model of the same name.
const idOf = (name: string, withKey: boolean) => `${withKey ? 'key' : 'server'} ${name}`;

function describe(choice: ModelChoice, tested: ModelChoice | undefined): string {
  if (choice.withKey) {
    return 'Costs you money for each answer';
  }
  if (choice.isTested) {
    return 'The one this room was tested with';
  }
  if (!choice.sizeMb || !tested?.sizeMb) {
    return 'Not tested by the author of the room';
  }
  return choice.sizeMb < tested.sizeMb ? 'Smaller, for a weaker graphics card' : 'Bigger, slower and usually harder to trick';
}

// The AI model of a room of the store, for this teacher. Another model counts only after pwnlabs solved the room with it.
@Component({
  imports: [RouterLink],
  selector: 'app-room-model',
  styleUrl: './room-model.scss',
  templateUrl: './room-model.html',
})
export class RoomModel implements OnInit {
  private readonly api = inject(RoomsApi);
  private timer?: ReturnType<typeof setTimeout>;
  private gone = false;

  readonly slug = input.required<string>();

  protected readonly state = signal<RoomModels | null>(null);
  protected readonly choosing = signal(false);
  protected readonly picked = signal('');
  protected readonly logged = signal(false);
  protected readonly busy = signal(false);
  protected readonly done = signal('');
  protected readonly error = signal('');

  protected readonly running = computed(() => this.state()?.test?.status === 'Running');
  protected readonly failed = computed(() => {
    const test = this.state()?.test;
    return test?.status === 'Failed' ? { ...test, id: idOf(test.model, test.withKey), isHere: this.find(idOf(test.model, test.withKey))?.isHere ?? false } : null;
  });
  protected readonly currentId = computed(() => idOf(this.state()!.current, this.state()!.withKey));
  // What the teacher reads after the name of the model.
  protected readonly about = computed(() => {
    const { passed, withKey } = this.state()!;
    if (this.find(this.currentId())?.isTested) {
      return { text: 'the one it was tested with', bad: false };
    }
    const whose = withKey ? 'your API key' : 'your choice';
    if (passed) {
      return { text: whose, bad: false };
    }
    return { text: `${whose}, ${passed === false ? 'the test did not pass' : 'not tested with this version of the room'}`, bad: true };
  });
  protected readonly missing = computed(() => !this.find(this.currentId())?.isHere);
  // Without Ollama only the key is left.
  protected readonly canChange = computed(() => !!this.state()?.hasOllama || !!this.state()?.choices.some((choice) => choice.withKey));
  protected readonly groups = computed(() => {
    const { choices, hasOllama } = this.state()!;
    const tested = choices.find((choice) => choice.isTested);
    const group = (withKey: boolean) => choices.filter((choice) => choice.withKey === withKey).map((choice) => ({
      id: idOf(choice.name, withKey),
      name: choice.name,
      what: describe(choice, tested),
      where: withKey ? '' : choice.isHere ? 'On this server' : choice.sizeMb ? `${gigabytes(choice.sizeMb)} to download` : 'It has to be downloaded',
    }));
    const [server, key] = [hasOllama ? group(false) : [], group(true)];
    return [{ name: key.length ? 'On the server' : '', list: server }, { name: 'With your API key', list: key }].filter((part) => part.list.length);
  });
  // The button under the list; null while nothing would change.
  protected readonly action = computed(() => {
    const choice = this.find(this.picked());
    if (!choice || this.running() || this.failed() || (this.picked() === this.currentId() && choice.isHere)) {
      return null;
    }
    return `${choice.isHere ? 'Use it' : 'Download it'}${choice.isTested ? '' : ' and test the room'}`;
  });

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      this.gone = true;
      clearTimeout(this.timer);
    });
  }

  ngOnInit(): void {
    this.load();
  }

  protected flip(): void {
    this.choosing.update((open) => !open);
    this.done.set('');
    const { test } = this.state()!;
    this.picked.set(test ? idOf(test.model, test.withKey) : this.currentId());
  }

  protected pick(id: string): void {
    this.picked.set(id);
    this.done.set('');
    // Another choice is also an answer to a test that failed.
    if (this.failed() && id !== this.failed()!.id) {
      this.run(this.api.keepModel(this.slug()), id);
    }
  }

  protected change(id: string, anyway = false): void {
    const { name, withKey } = this.find(id)!;
    this.run(this.api.changeModel(this.slug(), name, withKey, anyway), id);
  }

  protected keep(): void {
    this.run(this.api.keepModel(this.slug()), this.currentId());
  }

  private find(id: string): ModelChoice | undefined {
    return this.state()?.choices.find((choice) => idOf(choice.name, choice.withKey) === id);
  }

  private run(request: Observable<void>, picked: string): void {
    this.busy.set(true);
    this.error.set('');
    this.done.set('');
    this.logged.set(false);
    request.subscribe({
      next: () => {
        this.picked.set(picked);
        this.load();
      },
      error: (response: HttpErrorResponse) => {
        this.busy.set(false);
        this.error.set(response.error?.detail ?? 'That did not work. Try again.');
      },
    });
  }

  private load(): void {
    clearTimeout(this.timer);
    this.api.getModel(this.slug()).subscribe({
      next: (state) => {
        const before = this.state();
        this.busy.set(false);
        this.error.set('');
        this.state.set(state);
        if (state.test) {
          // A test is what matters now, also after coming back to the page.
          this.choosing.set(true);
          this.picked.update((id) => (before ? id : idOf(state.test!.model, state.test!.withKey)));
        } else if (before?.test?.status === 'Running' && before.test.model === state.current && before.test.withKey === state.withKey) {
          this.done.set(`${this.find(this.currentId())!.isTested ? 'It is here.' : 'Solved.'} New labs of this room use ${state.current}.`);
        }
        if (state.test?.status === 'Running' && !this.gone) {
          this.timer = setTimeout(() => this.load(), REFRESH_MS);
        }
      },
      error: () => {
        this.busy.set(false);
        // One lost answer does not end the watching.
        if (this.running() && !this.gone) {
          this.timer = setTimeout(() => this.load(), REFRESH_MS);
        } else {
          this.error.set('The AI model of this room could not be loaded.');
        }
      },
    });
  }
}

import { Component, DestroyRef, OnInit, computed, inject, input, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { Observable } from 'rxjs';
import { ModelChoice, RoomModels } from '../../../core/api/room.model';
import { RoomsApi } from '../../../core/api/rooms-api';
import { gigabytes } from '../../../shared/room-memory';

const REFRESH_MS = 2000;

function describe(choice: ModelChoice, tested: ModelChoice | undefined): string {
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
    return test?.status === 'Failed' ? { ...test, isHere: this.find(test.model)?.isHere ?? false } : null;
  });
  // What the teacher reads after the name of the model.
  protected readonly about = computed(() => {
    const { current, passed } = this.state()!;
    if (this.find(current)?.isTested) {
      return { text: 'the one it was tested with', bad: false };
    }
    if (passed) {
      return { text: 'your choice', bad: false };
    }
    return { text: passed === false ? 'your choice, the test did not pass' : 'your choice, not tested with this version of the room', bad: true };
  });
  protected readonly missing = computed(() => !this.find(this.state()!.current)?.isHere);
  protected readonly choices = computed(() => {
    const choices = this.state()!.choices;
    const tested = choices.find((choice) => choice.isTested);
    return choices.map((choice) => ({
      name: choice.name,
      what: describe(choice, tested),
      where: choice.isHere ? 'On this server' : choice.sizeMb ? `${gigabytes(choice.sizeMb)} to download` : 'It has to be downloaded',
    }));
  });
  // The button under the list; null while nothing would change.
  protected readonly action = computed(() => {
    const choice = this.find(this.picked());
    if (!choice || this.running() || this.failed() || (choice.name === this.state()!.current && choice.isHere)) {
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
    this.picked.set(this.state()!.test?.model ?? this.state()!.current);
  }

  protected pick(name: string): void {
    this.picked.set(name);
    this.done.set('');
    // Another choice is also an answer to a test that failed.
    if (this.failed() && name !== this.failed()!.model) {
      this.run(this.api.keepModel(this.slug()), name);
    }
  }

  protected change(model: string, anyway = false): void {
    this.run(this.api.changeModel(this.slug(), model, anyway), model);
  }

  protected keep(): void {
    this.run(this.api.keepModel(this.slug()), this.state()!.current);
  }

  private find(name: string): ModelChoice | undefined {
    return this.state()?.choices.find((choice) => choice.name === name);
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
          this.picked.update((name) => (before ? name : state.test!.model));
        } else if (before?.test?.status === 'Running' && before.test.model === state.current) {
          this.done.set(`${this.find(state.current)!.isTested ? 'It is here.' : 'Solved.'} New labs of this room use ${state.current}.`);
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

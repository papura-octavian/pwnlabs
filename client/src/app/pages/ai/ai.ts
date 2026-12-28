import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { RouterLink } from '@angular/router';
import { Observable } from 'rxjs';
import { AiApi } from '../../core/api/ai-api';
import { TeacherAi, TeacherAiRoom } from '../../core/api/ai.model';
import { AnswersEach, answers } from '../../shared/answers-each/answers-each';
import { count } from '../../shared/cells';

const REFRESH_MS = 3000;
const USUAL_ANSWERS = 100;
// For a teacher without students yet.
const USUAL_CLASS = 25;
// What the server writes before a test begins.
const WAITS = 'Waiting for its turn.';

// Only suggestions while typing: any other address works too.
const KNOWN = [
  { name: 'Anthropic', address: 'https://api.anthropic.com/v1' },
  { name: 'OpenAI', address: 'https://api.openai.com/v1' },
  { name: 'Google Gemini', address: 'https://generativelanguage.googleapis.com/v1beta/openai' },
  { name: 'OpenRouter', address: 'https://openrouter.ai/api/v1' },
];

const HELLO = 'Copy it from your account there. pwnlabs asks for the list of models, which costs nothing.';

interface Said {
  text: string;
  kind: 'muted' | 'success' | 'error';
}

function stateOf({ withKey, passed, test }: TeacherAiRoom): { text: string; css: string } {
  if (test?.status === 'Running') {
    return test.text === WAITS ? { text: 'Waits', css: 'muted' } : { text: 'Testing', css: '' };
  }
  if (test?.withKey) {
    return { text: 'Not solved with it', css: 'error' };
  }
  if (!withKey) {
    return { text: '', css: '' };
  }
  return passed ? { text: 'Works', css: 'success' } : { text: passed === false ? 'Not solved with it' : 'Not tested', css: 'error' };
}

// Where the answers of the AI rooms of this teacher come from: the server, or a company through their own key.
@Component({
  imports: [AnswersEach, RouterLink],
  selector: 'app-ai',
  styleUrl: './ai.scss',
  templateUrl: './ai.html',
})
export class Ai {
  private readonly api = inject(AiApi);
  private timer?: ReturnType<typeof setTimeout>;
  private gone = false;

  protected readonly known = KNOWN;
  protected readonly count = count;

  protected readonly ai = signal<TeacherAi | null>(null);
  protected readonly failed = signal(false);
  protected readonly way = signal<'server' | 'key'>('server');

  // The key: what is typed, and the models it can use once it was checked.
  protected readonly replacing = signal(false);
  protected readonly address = signal('');
  protected readonly typed = signal('');
  protected readonly models = signal<string[] | null>(null);
  protected readonly checking = signal(false);
  protected readonly said = signal<Said>({ text: HELLO, kind: 'muted' });

  protected readonly model = signal('');
  protected readonly most = signal(USUAL_ANSWERS);
  protected readonly busy = signal(false);
  protected readonly saved = signal(false);
  protected readonly asking = signal(false);
  protected readonly error = signal('');

  protected readonly key = computed(() => this.ai()?.key ?? null);
  protected readonly typing = computed(() => this.replacing() || !this.key()?.works);
  // The rest of the form has a meaning only for a key that works.
  protected readonly ready = computed(() => !this.typing() || this.models() !== null);
  protected readonly choices = computed(() => {
    const own = this.typing() ? [] : [this.key()!.model];
    return [...new Set([...own, ...(this.models() ?? [])])].sort();
  });
  protected readonly host = computed(() => {
    try {
      return (this.typing() ? new URL(this.address()).host : this.key()!.host) || 'that company';
    } catch {
      return 'that company';
    }
  });
  protected readonly canCheck = computed(() => /^https:\/\/.+/.test(this.address().trim()) && !!this.typed().trim() && !this.checking());

  protected readonly rooms = computed(() => (this.ai()?.rooms ?? []).map((room) => ({
    ...room, from: `${room.model}, ${room.withKey ? 'your key' : 'the server'}`, state: stateOf(room),
  })));
  protected readonly testing = computed(() => this.rooms().some((room) => room.test?.status === 'Running'));
  protected readonly withKey = computed(() => this.rooms().filter((room) => room.withKey).length);
  protected readonly usesKey = computed(() => this.rooms().some((room) => room.withKey || room.test?.withKey));
  // Rooms that nobody tried with the chosen model yet.
  protected readonly untested = computed(() => this.rooms().some((room) =>
    !(room.withKey && room.model === this.model()) && !(room.test?.withKey && room.test.model === this.model())));
  protected readonly action = computed(() => {
    const key = this.key();
    if (this.typing() || !key || this.model() !== key.model || (this.untested() && !this.testing())) {
      return this.rooms().length ? 'Save and test the rooms' : 'Save';
    }
    return this.most() === key.answersEach ? null : 'Save';
  });

  protected readonly lead = computed(() => {
    const rooms = this.rooms().length;
    return rooms ? `In ${rooms === 1 ? 'one' : rooms} of your rooms students talk to an AI. Choose where its answers come from.`
      : 'You have no rooms with an AI in them yet. When you install one, its answers come from here.';
  });
  protected readonly sum = computed(() => {
    const students = this.ai()?.largestClass || USUAL_CLASS;
    return `In a class of ${students} that is at most ${answers(students, this.most())} answers in a session. After that the AI stops answering that student.`;
  });
  protected readonly roomsSay = computed(() => {
    const [all, own] = [this.rooms().length, this.withKey()];
    const tested = this.rooms().find((room) => room.test?.status === 'Running');
    if (tested) {
      return `Testing ${all === 1 ? 'it' : 'them'} with ${tested.test!.model}. You can leave this page.`;
    }
    if (!own || own === all) {
      return all === 1 ? `It uses ${own ? 'your key' : 'the server'} now.` : `All of them use ${own ? 'your key' : 'the server'} now.`;
    }
    return `${own} ${own === 1 ? 'uses' : 'use'} your key, ${all - own === 1 ? 'one stays' : `${all - own} stay`} on the server.`;
  });

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      this.gone = true;
      clearTimeout(this.timer);
    });
    this.load(true);
  }

  protected typeAddress(address: string): void {
    this.address.set(address);
    this.forgetCheck();
  }

  protected typeKey(key: string): void {
    this.typed.set(key);
    this.forgetCheck();
  }

  protected check(event: Event): void {
    event.preventDefault();
    if (!this.canCheck()) {
      return;
    }
    this.checking.set(true);
    this.said.set({ text: `Asking ${this.host()}.`, kind: 'muted' });
    const asked = { address: this.address().trim(), key: this.typed().trim() };
    const isOld = () => asked.address !== this.address().trim() || asked.key !== this.typed().trim();
    this.api.check(asked).subscribe({
      next: (models) => {
        this.checking.set(false);
        if (isOld()) {
          return;
        }
        this.models.set(models);
        this.model.set(models.includes(this.model()) ? this.model() : models[0]);
        this.said.set({ text: 'The key works. Choose a model and save.', kind: 'success' });
      },
      error: (response: HttpErrorResponse) => {
        this.checking.set(false);
        if (!isOld()) {
          this.said.set({ text: response.error?.detail ?? 'The key could not be checked. Try again.', kind: 'error' });
        }
      },
    });
  }

  protected replace(): void {
    this.asking.set(false);
    this.saved.set(false);
    this.address.set(this.key()!.address);
    this.typed.set('');
    this.replacing.set(true);
    this.forgetCheck();
  }

  protected keepOld(): void {
    this.replacing.set(false);
    this.model.set(this.key()!.model);
    this.loadModels();
  }

  protected pick(model: string): void {
    this.model.set(model);
    this.saved.set(false);
  }

  protected setMost(most: number): void {
    this.most.set(most);
    this.saved.set(false);
  }

  protected save(): void {
    const typing = this.typing();
    this.run(this.api.save({
      address: typing ? this.address().trim() : this.key()!.address, key: typing ? this.typed().trim() : null,
      model: this.model(), answersEach: this.most(), testRooms: this.action() !== 'Save',
    }), () => {
      this.replacing.set(false);
      this.typed.set('');
      this.saved.set(true);
    });
  }

  protected remove(): void {
    this.run(this.api.remove(), () => {
      this.asking.set(false);
      this.replacing.set(false);
      this.address.set('');
      this.typed.set('');
      this.forgetCheck();
      this.way.set('server');
    });
  }

  protected useServer(): void {
    this.run(this.api.useServer(), () => undefined);
  }

  private forgetCheck(): void {
    this.models.set(null);
    this.saved.set(false);
    this.said.set({ text: HELLO, kind: 'muted' });
  }

  private run(request: Observable<void>, done: () => void): void {
    this.busy.set(true);
    this.error.set('');
    this.saved.set(false);
    request.subscribe({
      next: () => {
        this.busy.set(false);
        done();
        this.load();
      },
      error: (response: HttpErrorResponse) => {
        this.busy.set(false);
        this.error.set(response.error?.detail ?? 'That did not work. Try again.');
      },
    });
  }

  private load(first = false): void {
    clearTimeout(this.timer);
    this.api.get().subscribe({
      next: (ai) => {
        this.ai.set(ai);
        if (first && ai.key) {
          this.way.set('key');
          this.model.set(ai.key.model);
          this.most.set(ai.key.answersEach);
          this.address.set(ai.key.address);
          if (ai.key.works) {
            this.loadModels();
          } else {
            this.said.set({ text: 'pwnlabs cannot read this key any more. Put it in again.', kind: 'error' });
          }
        }
        this.watch();
      },
      // One lost answer does not end the watching.
      error: () => (this.ai() ? this.watch() : this.failed.set(true)),
    });
  }

  private watch(): void {
    if (this.testing() && !this.gone) {
      this.timer = setTimeout(() => this.load(), REFRESH_MS);
    }
  }

  // The list of the saved key. Without it the page still offers the model that is used now.
  private loadModels(): void {
    this.api.check({ address: this.key()!.address, key: null }).subscribe({
      next: (models) => !this.replacing() && this.models.set(models),
      error: () => undefined,
    });
  }
}

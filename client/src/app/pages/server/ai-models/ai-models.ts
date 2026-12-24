import { Component, computed, inject, input, output, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { ServerApi } from '../../../core/api/server-api';
import { ServerDetails, ServerModel } from '../../../core/api/server.model';
import { count } from '../../../shared/cells';
import { gigabytes } from '../../../shared/room-memory';

// The AI models on the server: which one the rooms use, if it fits the graphics card, and the ones nobody needs.
@Component({
  selector: 'app-ai-models',
  styleUrl: './ai-models.scss',
  templateUrl: './ai-models.html',
})
export class AiModels {
  private readonly api = inject(ServerApi);

  readonly server = input.required<ServerDetails>();
  readonly changed = output<void>();

  protected readonly asked = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal('');
  protected readonly gigabytes = gigabytes;

  protected readonly used = computed(() => this.server().ai?.models.find((model) => model.isUsed) ?? null);
  protected readonly load = computed(() => {
    const card = this.server().card;
    const model = this.used();
    if (!card || !model) {
      return null;
    }
    const fits = model.needsMb <= card.memoryMb;
    return {
      fits,
      width: `${Math.min(100, (100 * model.needsMb) / card.memoryMb)}%`,
      text: fits
        ? `${model.name} takes about ${gigabytes(model.needsMb)} of the ${gigabytes(card.memoryMb)} while it answers.`
        : `${model.name} needs about ${gigabytes(model.needsMb)}, more than the card has. It works, but it answers slowly.`,
    };
  });

  protected useOf(model: ServerModel): string {
    const rooms = this.server().ai!.rooms;
    if (!model.isUsed) {
      return 'No room uses it';
    }
    return rooms ? `Used by ${count(rooms, 'room')}` : 'For the rooms with an AI in them';
  }

  protected remove(model: ServerModel): void {
    this.busy.set(true);
    this.error.set('');
    this.api.removeModel(model.name).subscribe({
      next: () => {
        this.busy.set(false);
        this.asked.set(null);
        this.changed.emit();
      },
      error: (response: HttpErrorResponse) => {
        this.busy.set(false);
        this.error.set(response.error?.detail ?? 'The model could not be removed. Try again.');
      },
    });
  }
}

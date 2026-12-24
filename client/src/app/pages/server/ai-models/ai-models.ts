import { Component, computed, inject, input, output, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { ServerApi } from '../../../core/api/server-api';
import { ServerDetails, ServerModel } from '../../../core/api/server.model';
import { count } from '../../../shared/cells';
import { gigabytes } from '../../../shared/room-memory';

// The AI models on the server: which ones the rooms use, if they fit the graphics card, and the ones nobody needs.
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

  protected readonly used = computed(() => this.server().ai?.models.filter((model) => model.rooms > 0) ?? []);
  protected readonly load = computed(() => {
    const card = this.server().card;
    const used = this.used();
    if (!card || !used.length) {
      return null;
    }
    const needsMb = used.reduce((sum, model) => sum + model.needsMb, 0);
    const largest = used.reduce((a, b) => (b.needsMb > a.needsMb ? b : a));
    const all = gigabytes(card.memoryMb);
    // More than the card has: the parts fill the bar and keep their proportions.
    const parts = used.map((model) => ({ name: model.name, width: `${(100 * model.needsMb) / Math.max(needsMb, card.memoryMb)}%` }));
    if (largest.needsMb > card.memoryMb) {
      return { parts, fits: false, text: `${largest.name} needs about ${gigabytes(largest.needsMb)}, more than the card has. It works, but it answers slowly.` };
    }
    if (needsMb > card.memoryMb) {
      return { parts, fits: false, text: `Together they need about ${gigabytes(needsMb)}, more than the ${all} of the card. In the same lesson they take turns and students wait longer.` };
    }
    return {
      parts, fits: true,
      text: used.length === 1 ? `${largest.name} takes about ${gigabytes(needsMb)} of the ${all} while it answers.`
        : `About ${gigabytes(needsMb)} of the ${all} if all of them answer in the same lesson.`,
    };
  });

  protected useOf(model: ServerModel): string {
    return model.rooms ? `Used by ${count(model.rooms, 'room')}` : 'No room uses it';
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

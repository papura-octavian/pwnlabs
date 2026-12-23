import { Component, ElementRef, afterNextRender, computed, inject, output, signal, viewChild } from '@angular/core';
import { ThemeStore } from '../../core/theme/theme-store';
import { Icon } from '../icon/icon';
import { DEFAULT, PRESETS, Theme, cssVariables, sameTheme } from '../../core/theme/theme-colors';

// The panel where a user picks the colours of the platform. The page behind it follows at once;
// closing the panel without saving brings the old colours back.
@Component({
  imports: [Icon],
  selector: 'app-appearance',
  styleUrl: './appearance.scss',
  templateUrl: './appearance.html',
  host: { '(keydown.escape)': 'close()' },
})
export class Appearance {
  readonly closed = output<void>();

  private readonly themeStore = inject(ThemeStore);
  private readonly closeButton = viewChild.required<ElementRef<HTMLButtonElement>>('closeButton');

  protected readonly theme = this.themeStore.theme;
  protected readonly state = signal<'editing' | 'saving' | 'saved' | 'failed'>('editing');
  protected readonly colors = [
    { key: 'background', label: 'Background' },
    { key: 'accent', label: 'Accent' },
    { key: 'text', label: 'Text' },
  ] as const;

  protected readonly presets = computed(() =>
    PRESETS.map((preset) => ({ preset, css: cssVariables(preset), current: sameTheme(preset, this.theme()) })),
  );

  constructor() {
    afterNextRender(() => this.closeButton().nativeElement.focus());
  }

  protected pick(theme: Theme): void {
    this.state.set('editing');
    this.themeStore.preview(theme);
  }

  protected change(key: keyof Theme, event: Event): void {
    const value = (event.target as HTMLInputElement).value;
    this.pick({ ...this.theme(), [key]: key === 'glow' ? Number(value) : value });
  }

  protected backToDefault(): void {
    this.pick(DEFAULT);
  }

  protected save(): void {
    this.state.set('saving');
    this.themeStore.save().subscribe({
      next: () => this.state.set('saved'),
      error: () => this.state.set('failed'),
    });
  }

  protected close(): void {
    this.themeStore.cancelPreview();
    this.closed.emit();
  }
}

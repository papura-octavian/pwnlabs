import { Component, DestroyRef, ElementRef, afterNextRender, inject, input, output, signal, viewChild } from '@angular/core';
import RFB from '@novnc/novnc';
import { AuthStore } from '../../core/auth/auth-store';

// The screen of a Kali desktop. The server decides what a visitor may do; viewOnly here only keeps
// the browser from sending keys that would be ignored.
@Component({
  selector: 'app-screen',
  styleUrl: './screen.scss',
  templateUrl: './screen.html',
})
export class Screen {
  readonly path = input.required<string>();
  readonly viewOnly = input(false);
  readonly copied = output<string>();

  protected readonly state = signal<'connecting' | 'connected' | 'closed'>('connecting');
  private readonly target = viewChild.required<ElementRef<HTMLElement>>('target');
  private readonly authStore = inject(AuthStore);
  private rfb: RFB | null = null;
  private destroyed = false;

  constructor() {
    afterNextRender(() => this.connect());
    inject(DestroyRef).onDestroy(() => {
      this.destroyed = true;
      this.rfb?.disconnect();
    });
  }

  paste(text: string): void {
    this.rfb?.clipboardPasteFrom(text);
    this.rfb?.focus();
  }

  protected async connect(): Promise<void> {
    this.state.set('connecting');
    let token: string;
    try {
      token = await this.authStore.freshAccessToken();
    } catch {
      this.state.set('closed');
      return;
    }
    if (this.destroyed) {
      return;
    }

    const url = `wss://${location.host}${this.path()}?access_token=${encodeURIComponent(token)}`;
    const rfb = new RFB(this.target().nativeElement, url, { shared: true });
    rfb.viewOnly = this.viewOnly();
    rfb.scaleViewport = true;
    // The desktop takes the size of the student's window; a visitor only scales the picture.
    rfb.resizeSession = !this.viewOnly();
    rfb.background = 'transparent';
    rfb.addEventListener('connect', () => {
      this.state.set('connected');
      rfb.focus();
    });
    rfb.addEventListener('disconnect', () => {
      this.rfb = null;
      this.state.set('closed');
    });
    rfb.addEventListener('clipboard', (event) => this.copied.emit((event as CustomEvent<{ text: string }>).detail.text));
    this.rfb = rfb;
  }
}

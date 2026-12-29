import { Component, DestroyRef, ElementRef, afterNextRender, inject, input, signal, viewChild } from '@angular/core';
import RFB from '@novnc/novnc';
import { AuthStore } from '../../core/auth/auth-store';

const KEY_V = 0x76;
const KEY_CONTROL = 0xffe3;
const KEY_SHIFT = 0xffe1;
const SMALLEST_DESKTOP = 500;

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

  protected readonly state = signal<'connecting' | 'connected' | 'closed'>('connecting');
  private readonly target = viewChild.required<ElementRef<HTMLElement>>('target');
  private readonly pasteBox = viewChild<ElementRef<HTMLTextAreaElement>>('pasteBox');
  private readonly authStore = inject(AuthStore);
  private rfb: RFB | null = null;
  private destroyed = false;
  // The text last copied in Kali could not be put on the computer's clipboard, so it is newer than what is there.
  private newerInKali = false;
  // The Control and Shift keys that are down now, by their code: ControlLeft, ShiftRight...
  private readonly held = new Set<string>();

  constructor() {
    afterNextRender(() => this.connect());
    // Before noVNC, which listens on its canvas and keeps every key from the browser.
    const onKeyDown = (event: KeyboardEvent) => this.onKeyDown(event);
    const onKeyUp = (event: KeyboardEvent) => this.held.delete(event.code);
    const onBlur = () => {
      this.newerInKali = false;
      this.held.clear();
    };
    window.addEventListener('keydown', onKeyDown, true);
    window.addEventListener('keyup', onKeyUp, true);
    window.addEventListener('blur', onBlur);
    inject(DestroyRef).onDestroy(() => {
      window.removeEventListener('keydown', onKeyDown, true);
      window.removeEventListener('keyup', onKeyUp, true);
      window.removeEventListener('blur', onBlur);
      this.destroyed = true;
      this.rfb?.disconnect();
    });
  }

  // Ctrl+V and Ctrl+Shift+V paste what is on this computer's clipboard. The keys are kept from noVNC and
  // left to the browser, which then hands over the text in a paste event, without asking for permission.
  private onKeyDown(event: KeyboardEvent): void {
    if (event.key === 'Control' || event.key === 'Shift') {
      this.held.add(event.code);
    }

    const box = this.pasteBox()?.nativeElement;
    const inScreen = this.target().nativeElement.contains(document.activeElement);
    if (event.code !== 'KeyV' || !event.ctrlKey || event.altKey || event.metaKey || !this.rfb || !box || !inScreen) {
      return;
    }

    event.stopImmediatePropagation();
    const modifiers = [...this.held];
    const finish = (text: string) => {
      clearTimeout(noPaste);
      box.onpaste = null;
      if (text && !this.newerInKali) {
        this.rfb?.clipboardPasteFrom(text);
      }
      this.rfb?.focus();
      this.pressPaste(modifiers);
    };
    box.onpaste = (paste) => {
      paste.preventDefault();
      finish(paste.clipboardData?.getData('text/plain') ?? '');
    };
    // An empty clipboard gives no paste event in some browsers.
    const noPaste = setTimeout(() => finish(''), 100);
    box.focus({ preventScroll: true });
  }

  // Always Ctrl+V: the terminal in Kali pastes with it too. Then Control and Shift go back to how they are
  // on the keyboard; one that was let go while the text was on its way would stay down in Kali.
  private pressPaste(modifiers: string[]): void {
    const shifts = modifiers.filter((code) => code.startsWith('Shift'));
    const control = modifiers.find((code) => code.startsWith('Control')) ?? 'ControlLeft';

    shifts.forEach((code) => this.rfb?.sendKey(KEY_SHIFT, code, false));
    this.rfb?.sendKey(KEY_CONTROL, control, true);
    this.rfb?.sendKey(KEY_V, 'KeyV');
    if (!this.held.has(control)) {
      this.rfb?.sendKey(KEY_CONTROL, control, false);
    }
    shifts.filter((code) => this.held.has(code)).forEach((code) => this.rfb?.sendKey(KEY_SHIFT, code, true));
  }

  private copyOut(text: string): void {
    // The terminal copies nothing when nothing is selected. That must not erase the clipboard.
    if (!text) {
      return;
    }
    navigator.clipboard?.writeText(text).then(
      () => (this.newerInKali = false),
      () => (this.newerInKali = true),
    );
  }

  focus(): void {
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
    // The desktop takes the size of the student's window; a visitor only scales the picture. On a phone nothing of
    // Kali would fit in that size, so there it stays a normal screen, shown smaller.
    rfb.resizeSession = !this.viewOnly() && Math.min(innerWidth, innerHeight) >= SMALLEST_DESKTOP;
    rfb.background = 'transparent';
    rfb.addEventListener('connect', () => {
      this.state.set('connected');
      rfb.focus();
    });
    rfb.addEventListener('disconnect', () => {
      this.rfb = null;
      this.state.set('closed');
    });
    if (!this.viewOnly()) {
      rfb.addEventListener('clipboard', (event) => this.copyOut((event as CustomEvent<{ text: string }>).detail.text));
    }
    this.rfb = rfb;
  }
}

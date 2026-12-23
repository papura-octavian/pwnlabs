import { Injectable, signal } from '@angular/core';
import { TeacherMessage } from '../api/session.model';

export const MESSAGE_MS = 5000;

// How long the tabs nobody looks at wait, so that one on the screen goes first.
const HEAD_START_MS = 300;

const wait = (ms: number) => new Promise<void>((resolve) => setTimeout(resolve, ms));

// The sound of a message from the teacher, and the notification of the operating system for a student who
// has no tab of pwnlabs on the screen, for example on the site of a lab. The popup itself is TeacherMessages.
@Injectable({ providedIn: 'root' })
export class MessageAlert {
  // 'default' means that the student was not asked yet.
  readonly permission = signal<NotificationPermission>('Notification' in window ? Notification.permission : 'denied');

  // Browsers show the question only after a click.
  async askPermission(): Promise<void> {
    this.permission.set(await Notification.requestPermission());
  }

  // Every open tab gets the message, but only one makes the sound. If that one is hidden, all of them are.
  async announce(message: TeacherMessage): Promise<void> {
    if (document.hidden) {
      await wait(HEAD_START_MS);
    }
    if (!(await this.isFirst(message.id))) {
      return;
    }

    this.playSound();
    if (document.hidden) {
      this.notify(message);
    }
  }

  // Tabs share the locks of the browser: the first one to ask for the lock of this message gets it.
  private isFirst(id: string): Promise<boolean> {
    if (!navigator.locks) {
      return Promise.resolve(true);
    }
    return new Promise((resolve) => {
      navigator.locks
        .request(`pwnlabs-message-${id}`, { ifAvailable: true }, (lock) => {
          resolve(lock !== null);
          return lock ? wait(MESSAGE_MS) : undefined;
        })
        .catch(() => resolve(true));
    });
  }

  // Two short notes, made here so there is no file to load. A tab nobody clicked in yet stays silent:
  // browsers do not let it play.
  private playSound(): void {
    if (!('AudioContext' in window)) {
      return;
    }

    const audio = new AudioContext();
    [880, 1175].forEach((frequency, i) => {
      const start = audio.currentTime + i * 0.13;
      const note = audio.createOscillator();
      const volume = audio.createGain();
      note.frequency.value = frequency;
      volume.gain.setValueAtTime(0, start);
      volume.gain.linearRampToValueAtTime(0.2, start + 0.01);
      volume.gain.exponentialRampToValueAtTime(0.001, start + 0.5);
      note.connect(volume).connect(audio.destination);
      note.start(start);
      note.stop(start + 0.5);
    });
    setTimeout(() => audio.close(), 2000);
  }

  private notify(message: TeacherMessage): void {
    // Asked again, not read from the signal: the student may have answered in another tab.
    if (!('Notification' in window) || Notification.permission !== 'granted') {
      return;
    }

    try {
      // Silent: the sound was already played.
      const notification = new Notification('Message from your teacher', { body: message.text, icon: '/favicon.ico', silent: true });
      notification.onclick = () => {
        window.focus();
        notification.close();
      };
      setTimeout(() => notification.close(), MESSAGE_MS);
    } catch {
      // Browsers on phones have no notifications without a service worker.
    }
  }
}

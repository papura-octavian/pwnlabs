import { Component, DestroyRef, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { NAMES, lookOf, readBoard } from '../demo';

const STEP_MS = 7000;

const STEPS = [
  { title: 'Get rooms', text: 'A room is one exercise. Install a few from the store: ten easy ones are ready for a first lesson.', link: 'Open the store', path: '/store' },
  { title: 'Make a group', text: 'Paste the names of your class. pwnlabs makes the accounts and one class code. Print them or save them, because the passwords are shown only once.', link: 'Make a group', path: '/groups' },
  { title: 'Start a session', text: 'Choose the group, the rooms and how long it takes. Students see it when you press Start session.', link: 'New session', path: '/sessions/new' },
  { title: 'Watch them work', text: 'Every line is a student, every block is a room. Blocks fill as flags are found, and the ones who need help stand in a list of their own.', link: 'How to read the board', path: '/guide/board' },
  { title: 'Keep the results', text: 'When the time is over the labs stop. The board stays, and you can save it for your grades.', link: 'See your sessions', path: '/sessions' },
];

const late = (n: number) => `${(n * 0.12).toFixed(2)}s`;
const PASSWORDS = ['mfk7wq2hxa', 'tn4rzp9ecd', 'hw8ykb3vus', 'qx5jda7mgt', 'cr2nfe6pkw'];
const POINTS = [120, 105, 160, 45, 95, 60, 110, 60];

// The first lesson in five steps. They play once by themselves; a press on one of them stops it there.
@Component({
  imports: [RouterLink],
  selector: 'app-guide-steps',
  styleUrl: './guide-steps.scss',
  templateUrl: './guide-steps.html',
})
export class GuideSteps {
  protected readonly steps = STEPS;
  protected readonly step = signal(0);
  protected readonly playing = signal(!matchMedia('(prefers-reduced-motion: reduce)').matches);

  protected readonly rooms = [
    ['Back Room', 'back-room'], ['Chatty Concierge', 'chatty-concierge'], ['Spot the Phish', 'spot-the-phish'],
    ['Picture Perfect', 'picture-perfect'], ["Grandma's Recipe", 'grandmas-recipe'], ['Visitor Badge', 'visitor-badge'],
  ].map(([title, slug], i) => ({ title, image: `/api/v1/store/${slug}/image`, late: late(i), done: late(i + 6) }));
  protected readonly accounts = PASSWORDS.map((password, i) => ({
    name: NAMES[i], username: NAMES[i].toLowerCase().replace(' ', '.'), password, late: late(i), made: late(i * 1.5 + 8),
  }));
  protected readonly chosen = ['Back Room', 'Visitor Badge', 'Chatty Concierge', 'Guestbook'].map((title, i) => ({ title, late: late(i + 2) }));
  protected readonly board = readBoard(['ssssssn...', 'sssspsn...', 'ssssssssn.', 'sstn......', 'sssssn....', 'sspxn.....', 'ssssspn...', 'sssn......'])
    .map((line, i) => ({ name: line.name, cells: line.marks.map((mark, j) => ({ ...lookOf(mark), late: late(j * 2.6 + ((i * 7) % 5)) })) }));
  protected readonly results = NAMES.map((name, i) => ({ name, points: POINTS[i], width: `${POINTS[i] / 1.6}%` }))
    .sort((a, b) => b.points - a.points).map((result, i) => ({ ...result, late: late(i) }));

  constructor() {
    const timer = setInterval(() => {
      if (!this.playing()) {
        return;
      }
      if (this.step() === STEPS.length - 1) {
        this.playing.set(false);
      } else {
        this.step.update((step) => step + 1);
      }
    }, STEP_MS);
    inject(DestroyRef).onDestroy(() => clearInterval(timer));
  }

  protected pick(step: number): void {
    this.playing.set(false);
    this.step.set(step);
  }
}

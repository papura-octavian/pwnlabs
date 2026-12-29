import { TestBed } from '@angular/core/testing';
import { Level } from './level';

describe('Level', () => {
  for (const [level, bars, text] of [
    ['Intro', 1, 'Intro'], ['Easy', 2, 'Easy'], ['Medium', 3, 'Medium'], ['Hard', 4, 'Hard'], ['RedTeam', 5, 'Red Team'],
  ] as const) {
    it(`draws ${bars} of 5 bars for ${level}`, () => {
      const fixture = TestBed.createComponent(Level);
      fixture.componentRef.setInput('of', level);
      fixture.detectChanges();

      expect(fixture.nativeElement.querySelectorAll('i').length).toBe(5);
      expect(fixture.nativeElement.querySelectorAll('i.on').length).toBe(bars);
      expect(fixture.nativeElement.textContent).toBe(text);
    });
  }
});

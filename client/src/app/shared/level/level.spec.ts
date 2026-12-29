import { TestBed } from '@angular/core/testing';
import { Level } from './level';

describe('Level', () => {
  for (const [name, bars] of [['Intro', 1], ['Easy', 2], ['Medium', 3], ['Hard', 4]] as const) {
    it(`draws ${bars} of 4 bars for ${name}`, () => {
      const fixture = TestBed.createComponent(Level);
      fixture.componentRef.setInput('of', name);
      fixture.detectChanges();

      expect(fixture.nativeElement.querySelectorAll('i').length).toBe(4);
      expect(fixture.nativeElement.querySelectorAll('i.on').length).toBe(bars);
      expect(fixture.nativeElement.textContent).toBe(name);
    });
  }
});

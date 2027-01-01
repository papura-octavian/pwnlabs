import { TestBed } from '@angular/core/testing';
import { Level } from './level';

describe('Level', () => {
  const draw = (level: string): HTMLElement => {
    const fixture = TestBed.createComponent(Level);
    fixture.componentRef.setInput('of', level);
    fixture.detectChanges();
    return fixture.nativeElement;
  };

  for (const [level, bars] of [['Intro', 1], ['Easy', 2], ['Medium', 3], ['Hard', 4]] as const) {
    it(`draws ${bars} of 4 bars for ${level}`, () => {
      const element = draw(level);

      expect(element.querySelectorAll('i').length).toBe(4);
      expect(element.querySelectorAll('i.on').length).toBe(bars);
      expect(element.querySelector('svg')).toBeNull();
      expect(element.textContent?.trim()).toBe(level);
    });
  }

  it('draws a red hat with glasses in place of the bars for Red Team', () => {
    const element = draw('RedTeam');

    expect(element.querySelectorAll('i').length).toBe(0);
    expect(element.querySelector('svg')).not.toBeNull();
    expect(element.textContent?.trim()).toBe('RED TEAM');
  });
});

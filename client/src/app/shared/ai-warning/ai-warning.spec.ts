import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AiWarning } from './ai-warning';

describe('AiWarning', () => {
  function show(inRooms: boolean) {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    const fixture = TestBed.createComponent(AiWarning);
    fixture.componentRef.setInput('problem', { title: 'Ollama does not answer', text: 'It runs the AI models.', inRooms });
    fixture.detectChanges();
    return fixture;
  }

  it('looks again, and says when it did even if nothing changed', () => {
    const fixture = show(false);
    const page: HTMLElement = fixture.nativeElement;
    let presses = 0;
    fixture.componentInstance.again.subscribe(() => presses++);
    const check = (checking: boolean) => {
      fixture.componentRef.setInput('checking', checking);
      fixture.detectChanges();
    };

    // The page looks by itself too; that is not worth a word.
    check(true);
    check(false);
    expect(page.textContent).not.toContain('Checked at');

    page.querySelector('button')!.click();
    expect(presses).toBe(1);
    check(true);
    expect(page.querySelector('button')!.textContent).toBe('Checking...');
    check(false);
    fixture.detectChanges();
    expect(page.querySelector('button')!.textContent).toBe('Check again');
    expect(page.textContent).toMatch(/Checked at \d\d:\d\d:\d\d/);
  });

  it('leads to the rooms only when another model helps', () => {
    expect(show(false).nativeElement.querySelector('a')).toBeNull();
    TestBed.resetTestingModule();
    expect(show(true).nativeElement.querySelector('a').target).toBe('_blank');
  });
});

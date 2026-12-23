import { TestBed } from '@angular/core/testing';
import { Hint } from '../../core/api/session.model';
import { MessageList } from './message-list';

describe('MessageList', () => {
  // The newest first, as the server sends them.
  const messages = (count: number): Hint[] =>
    Array.from({ length: count }, (_, i) => ({ text: `message ${count - i}`, sentAt: new Date(2026, 0, 1, 10, count - i).toISOString() }));

  async function render(count: number) {
    const fixture = TestBed.createComponent(MessageList);
    const show = async (n: number) => {
      fixture.componentRef.setInput('messages', messages(n));
      await fixture.whenStable();
    };
    await show(count);
    const element = fixture.nativeElement as HTMLElement;
    return {
      show,
      texts: () => [...element.querySelectorAll('.text')].map((e) => e.textContent),
      button: () => element.querySelector('button'),
      click: async () => {
        element.querySelector('button')!.click();
        await fixture.whenStable();
      },
    };
  }

  it('shows a few messages without a button', async () => {
    const { texts, button } = await render(3);
    expect(texts()).toHaveLength(3);
    expect(button()).toBeNull();
  });

  it('shows the newest three of many, all of them on request, and folds again', async () => {
    const { texts, button, click } = await render(19);
    expect(texts()).toEqual(['message 19', 'message 18', 'message 17']);
    expect(button()!.textContent).toContain('Show 16 more');

    await click();
    expect(texts()).toHaveLength(19);
    expect(button()!.textContent).toContain('Show less');

    await click();
    expect(texts()).toHaveLength(3);
  });

  it('stays open when a new message comes', async () => {
    const { texts, click, show } = await render(5);
    await click();
    await show(6);
    expect(texts()).toHaveLength(6);
  });
});

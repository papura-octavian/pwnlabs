import { TestBed } from '@angular/core/testing';
import { Icon } from './icon';

describe('Icon', () => {
  it('draws the requested icon at the requested size', async () => {
    const fixture = TestBed.createComponent(Icon);
    fixture.componentRef.setInput('name', 'copy');
    fixture.componentRef.setInput('size', 16);
    await fixture.whenStable();

    const svg: SVGElement = fixture.nativeElement.querySelector('svg');
    expect(svg.getAttribute('width')).toBe('16');
    expect(svg.querySelector('rect')).not.toBeNull();
    expect(svg.namespaceURI).toBe('http://www.w3.org/2000/svg');
  });
});

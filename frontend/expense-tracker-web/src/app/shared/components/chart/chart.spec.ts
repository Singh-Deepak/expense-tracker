import { ComponentRef } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ChartConfiguration } from 'chart.js';
import { ChartView } from './chart';

const config = (values: number[]): ChartConfiguration => ({
  type: 'bar',
  data: { labels: values.map((_, i) => `d${i}`), datasets: [{ data: values }] },
});

describe('ChartView', () => {
  it('renders an accessible canvas', async () => {
    const fixture = TestBed.createComponent(ChartView);
    const ref = fixture.componentRef as ComponentRef<ChartView>;
    ref.setInput('config', config([1, 2]));
    ref.setInput('label', 'Daily spending bar chart');
    await fixture.whenStable();

    const canvas = (fixture.nativeElement as HTMLElement).querySelector('canvas')!;
    expect(canvas.getAttribute('role')).toBe('img');
    expect(canvas.getAttribute('aria-label')).toBe('Daily spending bar chart');
  });

  it('skips drawing instead of throwing when the canvas has no 2D context', async () => {
    const getContext = vi.spyOn(HTMLCanvasElement.prototype, 'getContext').mockReturnValue(null);
    try {
      const fixture = TestBed.createComponent(ChartView);
      const ref = fixture.componentRef as ComponentRef<ChartView>;
      ref.setInput('config', config([1]));
      ref.setInput('label', 'x');
      await fixture.whenStable();

      ref.setInput('config', config([3, 4, 5]));
      await expect(fixture.whenStable()).resolves.not.toThrow();
      expect(getContext).toHaveBeenCalled();
    } finally {
      getContext.mockRestore();
    }
  });

  it('applies the requested height to the host element', async () => {
    const fixture = TestBed.createComponent(ChartView);
    const ref = fixture.componentRef as ComponentRef<ChartView>;
    ref.setInput('config', config([1]));
    ref.setInput('label', 'x');
    ref.setInput('height', 300);
    await fixture.whenStable();

    expect((fixture.nativeElement as HTMLElement).style.height).toBe('300px');
  });
});

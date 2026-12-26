import { afterRenderEffect, Component, DestroyRef, ElementRef, inject, input, viewChild } from '@angular/core';
import {
  ArcElement,
  BarController,
  BarElement,
  CategoryScale,
  Chart,
  ChartConfiguration,
  DoughnutController,
  Filler,
  Legend,
  LinearScale,
  LineController,
  LineElement,
  PointElement,
  Tooltip,
} from 'chart.js';

// Registering only the pieces we use lets the bundler drop the rest of Chart.js.
Chart.register(
  ArcElement, BarController, BarElement, CategoryScale, DoughnutController,
  Filler, Legend, LinearScale, LineController, LineElement, PointElement, Tooltip,
);

// A thin Angular wrapper around Chart.js: pass a configuration, it draws and keeps the chart up to date.
@Component({
  selector: 'app-chart',
  host: { class: 'd-block position-relative', '[style.height.px]': 'height()' },
  template: `<canvas #canvas role="img" [attr.aria-label]="label()"></canvas>`,
})
export class ChartView {
  readonly config = input.required<ChartConfiguration>();
  readonly label = input.required<string>();
  readonly height = input(260);

  private readonly canvas = viewChild.required<ElementRef<HTMLCanvasElement>>('canvas');
  private chart?: Chart;

  constructor() {
    // Runs after the canvas is in the DOM, and again whenever the configuration signal changes.
    afterRenderEffect(() => this.render(this.canvas().nativeElement, this.config()));

    inject(DestroyRef).onDestroy(() => this.chart?.destroy());
  }

  private render(canvas: HTMLCanvasElement, config: ChartConfiguration): void {
    if (this.chart) {
      this.chart.data = config.data;
      this.chart.options = config.options ?? {};
      this.chart.update();
      return;
    }

    // Environments without canvas support (such as the unit-test DOM) simply skip drawing.
    if (!canvas.getContext('2d')) {
      return;
    }
    this.chart = new Chart(canvas, config);
  }
}

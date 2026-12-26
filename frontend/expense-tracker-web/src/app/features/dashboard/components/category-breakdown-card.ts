import { CurrencyPipe } from '@angular/common';
import { Component, computed, input } from '@angular/core';
import { ChartConfiguration } from 'chart.js';
import { environment } from '../../../../environments/environment';
import { CategoryBreakdownItem } from '../../../core/models/expense.models';
import { ChartView } from '../../../shared/components/chart/chart';
import { colorForCategory, formatMoney } from '../../../shared/utils/formatting';

// Doughnut chart plus a legend list. Used by both the monthly and the yearly summary.
@Component({
  selector: 'app-category-breakdown-card',
  imports: [CurrencyPipe, ChartView],
  template: `
    <div class="card border-0 shadow-sm h-100">
      <div class="card-header bg-white fw-semibold">{{ title() }}</div>
      <div class="card-body">
        @if (items().length > 0) {
          <app-chart [config]="chartConfig()" [label]="title() + ' chart'" [height]="220" />
          <ul class="list-unstyled mt-3 mb-0">
            @for (item of items(); track item.categoryId) {
              <li class="d-flex align-items-center gap-2 py-1">
                <span class="rounded-circle flex-shrink-0" style="width: 10px; height: 10px" [style.background-color]="color(item.categoryId)"></span>
                <span class="flex-grow-1 text-truncate">{{ item.categoryName }}</span>
                <span class="fw-medium">{{ item.total | currency: currency }}</span>
                <span class="text-muted small text-end" style="width: 3.5rem">{{ item.percentage }}%</span>
              </li>
            }
          </ul>
        } @else {
          <p class="text-muted mb-0">No spending to show.</p>
        }
      </div>
    </div>
  `,
})
export class CategoryBreakdownCard {
  readonly title = input.required<string>();
  readonly items = input.required<CategoryBreakdownItem[]>();

  protected readonly currency = environment.currency;
  protected readonly color = colorForCategory;

  protected readonly chartConfig = computed<ChartConfiguration>(() => ({
    type: 'doughnut',
    data: {
      labels: this.items().map((i) => i.categoryName),
      datasets: [
        {
          data: this.items().map((i) => i.total),
          backgroundColor: this.items().map((i) => colorForCategory(i.categoryId)),
          borderWidth: 2,
        },
      ],
    },
    options: {
      responsive: true,
      maintainAspectRatio: false,
      cutout: '62%',
      plugins: {
        legend: { display: false }, // the list below is the legend
        tooltip: { callbacks: { label: (ctx) => ` ${ctx.label}: ${formatMoney(ctx.parsed as number)}` } },
      },
    },
  }));
}

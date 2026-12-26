import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ChartConfiguration } from 'chart.js';
import { environment } from '../../../../environments/environment';
import { MonthlySummary } from '../../../core/models/summary.models';
import { ChartView } from '../../../shared/components/chart/chart';
import { StatCard } from '../../../shared/components/stat-card/stat-card';
import { formatMoney, MONTH_SHORT_NAMES } from '../../../shared/utils/formatting';
import { CategoryBreakdownCard } from './category-breakdown-card';

@Component({
  selector: 'app-monthly-summary',
  imports: [CurrencyPipe, DatePipe, RouterLink, ChartView, StatCard, CategoryBreakdownCard],
  templateUrl: './monthly-summary.html',
})
export class MonthlySummaryView {
  readonly summary = input.required<MonthlySummary>();

  protected readonly currency = environment.currency;

  protected readonly totalText = computed(() => formatMoney(this.summary().totalAmount));
  protected readonly averageText = computed(() => formatMoney(this.summary().averageDailySpending));
  protected readonly highestCategoryText = computed(() => this.summary().highestCategory?.categoryName ?? '—');
  protected readonly highestCategoryHint = computed(() => {
    const highest = this.summary().highestCategory;
    return highest ? `${formatMoney(highest.total)} · ${highest.percentage}%` : undefined;
  });
  protected readonly averageHint = computed(() => {
    const days = this.summary().daysCounted;
    return days === 0 ? 'Month has not started' : `Over ${days} ${days === 1 ? 'day' : 'days'}`;
  });

  protected readonly monthLabel = computed(() => `${MONTH_SHORT_NAMES[this.summary().month - 1]} ${this.summary().year}`);

  protected readonly dailyChart = computed<ChartConfiguration>(() => {
    const days = this.summary().dailyBreakdown;
    return {
      type: 'bar',
      data: {
        labels: days.map((d) => String(Number(d.date.slice(8, 10)))),
        datasets: [{ label: 'Spent', data: days.map((d) => d.total), backgroundColor: '#4e79a7', borderRadius: 3 }],
      },
      options: {
        responsive: true,
        maintainAspectRatio: false,
        plugins: {
          legend: { display: false },
          tooltip: {
            callbacks: {
              title: (items) => `${items[0].label} ${this.monthLabel()}`,
              label: (ctx) => ` ${formatMoney(ctx.parsed.y ?? 0)}`,
            },
          },
        },
        scales: {
          x: { grid: { display: false }, title: { display: true, text: 'Day of month' } },
          y: { beginAtZero: true },
        },
      },
    };
  });
}

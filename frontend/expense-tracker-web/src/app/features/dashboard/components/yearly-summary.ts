import { CurrencyPipe } from '@angular/common';
import { Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ChartConfiguration } from 'chart.js';
import { environment } from '../../../../environments/environment';
import { YearlySummary } from '../../../core/models/summary.models';
import { ChartView } from '../../../shared/components/chart/chart';
import { StatCard } from '../../../shared/components/stat-card/stat-card';
import { formatMoney, MONTH_NAMES, MONTH_SHORT_NAMES } from '../../../shared/utils/formatting';
import { CategoryBreakdownCard } from './category-breakdown-card';

interface MonthRow {
  name: string;
  month: number;
  total: number;
  count: number;
  barPercent: number;
  changePercent: number | null; // vs the previous month; null when there is nothing to compare with
}

@Component({
  selector: 'app-yearly-summary',
  imports: [CurrencyPipe, RouterLink, ChartView, StatCard, CategoryBreakdownCard],
  templateUrl: './yearly-summary.html',
})
export class YearlySummaryView {
  readonly summary = input.required<YearlySummary>();

  protected readonly currency = environment.currency;

  protected readonly totalText = computed(() => formatMoney(this.summary().totalAmount));
  protected readonly averageText = computed(() => formatMoney(this.summary().averageMonthlyAmount));
  protected readonly averageHint = computed(() => {
    const months = this.summary().activeMonths;
    return `Across ${months} ${months === 1 ? 'month' : 'months'} with spending`;
  });
  protected readonly highestText = computed(() => this.describe(this.summary().highestMonth));
  protected readonly lowestText = computed(() => this.describe(this.summary().lowestMonth));
  protected readonly highestHint = computed(() => this.amountOf(this.summary().highestMonth));
  protected readonly lowestHint = computed(() => this.amountOf(this.summary().lowestMonth));

  protected readonly rows = computed<MonthRow[]>(() => {
    const months = this.summary().monthlyBreakdown;
    const max = Math.max(0, ...months.map((m) => m.total));

    return months.map((m, index) => {
      const previous = index > 0 ? months[index - 1].total : 0;
      return {
        name: MONTH_NAMES[m.month - 1],
        month: m.month,
        total: m.total,
        count: m.count,
        barPercent: max === 0 ? 0 : (m.total / max) * 100,
        changePercent: previous > 0 ? Math.round(((m.total - previous) / previous) * 100) : null,
      };
    });
  });

  protected readonly trendChart = computed<ChartConfiguration>(() => ({
    type: 'line',
    data: {
      labels: MONTH_SHORT_NAMES,
      datasets: [
        {
          label: 'Spent',
          data: this.summary().monthlyBreakdown.map((m) => m.total),
          borderColor: '#4e79a7',
          backgroundColor: 'rgba(78, 121, 167, 0.15)',
          fill: true,
          tension: 0.3,
          pointRadius: 3,
        },
      ],
    },
    options: {
      responsive: true,
      maintainAspectRatio: false,
      plugins: {
        legend: { display: false },
        tooltip: { callbacks: { label: (ctx) => ` ${formatMoney(ctx.parsed.y ?? 0)}` } },
      },
      scales: { x: { grid: { display: false } }, y: { beginAtZero: true } },
    },
  }));

  private describe(item: { month: number } | null): string {
    return item ? MONTH_NAMES[item.month - 1] : '—';
  }

  private amountOf(item: { total: number } | null): string | undefined {
    return item ? formatMoney(item.total) : undefined;
  }
}

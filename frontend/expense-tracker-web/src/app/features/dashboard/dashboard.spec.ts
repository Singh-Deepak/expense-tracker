import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentRef } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { environment } from '../../../environments/environment';
import { MonthlySummary, YearlySummary } from '../../core/models/summary.models';
import { Dashboard } from './dashboard';

const food = { categoryId: 1, categoryName: 'Food', total: 400, count: 2, percentage: 40 };
const travel = { categoryId: 9, categoryName: 'Travel', total: 600, count: 1, percentage: 60 };

const monthly = (overrides: Partial<MonthlySummary> = {}): MonthlySummary => ({
  year: 2026,
  month: 3,
  totalAmount: 1000,
  transactionCount: 3,
  highestCategory: travel,
  averageDailySpending: 32.26,
  daysCounted: 31,
  categoryBreakdown: [travel, food],
  dailyBreakdown: [{ date: '2026-03-01', total: 0, count: 0 }],
  recentTransactions: [
    { expenseId: 'a', title: 'Flight', description: null, amount: 600, categoryId: 9, categoryName: 'Travel', expenseDate: '2026-03-10', paymentMethod: 'Upi', notes: null, createdAt: '', updatedAt: '' },
  ],
  ...overrides,
});

const months = (totals: Record<number, number>) =>
  Array.from({ length: 12 }, (_, i) => ({ month: i + 1, total: totals[i + 1] ?? 0, count: totals[i + 1] ? 1 : 0 }));

const yearly = (overrides: Partial<YearlySummary> = {}): YearlySummary => ({
  year: 2026,
  totalAmount: 600,
  transactionCount: 3,
  highestMonth: { month: 6, total: 300, count: 1 },
  lowestMonth: { month: 1, total: 100, count: 1 },
  averageMonthlyAmount: 200,
  activeMonths: 3,
  monthlyBreakdown: months({ 1: 100, 6: 300, 7: 150 }),
  categoryBreakdown: [travel, food],
  ...overrides,
});

describe('Dashboard', () => {
  let http: HttpTestingController;
  let navigate: ReturnType<typeof vi.spyOn>;

  beforeEach(async () => {
    // The test DOM has no canvas; ChartView then skips drawing (and we avoid noisy "not implemented" logs).
    vi.spyOn(HTMLCanvasElement.prototype, 'getContext').mockReturnValue(null);
    localStorage.clear();
    await TestBed.configureTestingModule({
      imports: [Dashboard],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
    http = TestBed.inject(HttpTestingController);
    navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
  });

  afterEach(() => vi.restoreAllMocks());

  async function render(inputs: Record<string, string>) {
    const fixture = TestBed.createComponent(Dashboard);
    for (const [name, value] of Object.entries(inputs)) {
      (fixture.componentRef as ComponentRef<Dashboard>).setInput(name, value);
    }
    await fixture.whenStable();
    return { fixture, el: fixture.nativeElement as HTMLElement };
  }

  const flushMonthly = async (fixture: { whenStable: () => Promise<unknown> }, data: MonthlySummary) => {
    http.expectOne((r) => r.url === `${environment.apiUrl}/summary/monthly`).flush(data);
    await fixture.whenStable();
  };
  const flushYearly = async (fixture: { whenStable: () => Promise<unknown> }, data: YearlySummary) => {
    http.expectOne((r) => r.url === `${environment.apiUrl}/summary/yearly`).flush(data);
    await fixture.whenStable();
  };

  it('defaults to the monthly view for the current month', async () => {
    const now = new Date();
    const { fixture } = await render({});

    const req = http.expectOne((r) => r.url === `${environment.apiUrl}/summary/monthly`);
    expect(req.request.params.get('year')).toBe(String(now.getFullYear()));
    expect(req.request.params.get('month')).toBe(String(now.getMonth() + 1));
    req.flush(monthly());
    await fixture.whenStable();
  });

  it('shows the monthly figures: total, transactions, top category and average', async () => {
    const { fixture, el } = await render({ view: 'monthly', year: '2026', month: '3' });
    await flushMonthly(fixture, monthly());

    const text = el.textContent ?? '';
    expect(text).toContain('Total spent');
    expect(text).toContain('$1,000.00'.replace('$', '₹'));
    expect(text).toContain('Travel');
    expect(text).toContain('₹32.26');
    expect(text).toContain('Over 31 days');
    expect(el.querySelectorAll('app-chart').length).toBe(2);
    expect(el.textContent).toContain('Flight');
  });

  it('shows an empty state for a month without expenses', async () => {
    const { fixture, el } = await render({ view: 'monthly', year: '2026', month: '8' });
    await flushMonthly(fixture, monthly({ month: 8, totalAmount: 0, transactionCount: 0, highestCategory: null, categoryBreakdown: [], recentTransactions: [] }));

    expect(el.textContent).toContain('No expenses in Aug 2026');
    expect(el.querySelector('app-chart')).toBeNull();
  });

  it('shows the yearly figures and a twelve-row month comparison', async () => {
    const { fixture, el } = await render({ view: 'yearly', year: '2026' });
    await flushYearly(fixture, yearly());

    const text = el.textContent ?? '';
    expect(text).toContain('Highest month');
    expect(text).toContain('June');
    expect(text).toContain('Lowest month');
    expect(text).toContain('Across 3 months with spending');
    expect(el.querySelectorAll('tbody tr').length).toBe(12);
    expect(el.querySelectorAll('app-chart').length).toBe(2);
  });

  it('shows month-over-month change in the yearly table', async () => {
    const { fixture, el } = await render({ view: 'yearly', year: '2026' });
    await flushYearly(fixture, yearly());

    const rows = [...el.querySelectorAll('tbody tr')].map((r) => r.textContent ?? '');
    expect(rows[6]).toContain('July');
    expect(rows[6]).toContain('▼ 50%'); // July 150 vs June 300
    expect(rows[0]).toContain('—'); // January has no previous month
    expect(rows[1]).toContain('▼ 100%'); // February 0 vs January 100
    expect(rows[2]).toContain('—'); // March: previous month was 0, so a percentage is meaningless
  });

  it('shows an empty state for a year without expenses', async () => {
    const { fixture, el } = await render({ view: 'yearly', year: '2020' });
    await flushYearly(fixture, yearly({ year: 2020, totalAmount: 0, transactionCount: 0, highestMonth: null, lowestMonth: null, categoryBreakdown: [], monthlyBreakdown: months({}) }));

    expect(el.textContent).toContain('No expenses in 2020');
  });

  it('switches view through the URL and keeps the selected year and month', async () => {
    const { fixture, el } = await render({ view: 'monthly', year: '2026', month: '3' });
    await flushMonthly(fixture, monthly());

    [...el.querySelectorAll<HTMLButtonElement>('.btn-group button')].find((b) => b.textContent?.includes('Yearly'))!.click();

    expect(navigate).toHaveBeenCalledWith([], expect.objectContaining({ queryParams: { view: 'yearly', year: 2026, month: 3 } }));
  });

  it('changes the month and year through the selectors', async () => {
    const { fixture, el } = await render({ view: 'monthly', year: '2026', month: '3' });
    await flushMonthly(fixture, monthly());

    const month = el.querySelector<HTMLSelectElement>('select[aria-label=Month]')!;
    month.value = '7';
    month.dispatchEvent(new Event('change'));
    expect(navigate).toHaveBeenLastCalledWith([], expect.objectContaining({ queryParams: { view: 'monthly', year: 2026, month: 7 } }));

    const year = el.querySelector<HTMLSelectElement>('select[aria-label=Year]')!;
    year.value = '2025';
    year.dispatchEvent(new Event('change'));
    expect(navigate).toHaveBeenLastCalledWith([], expect.objectContaining({ queryParams: { view: 'monthly', year: 2025, month: 3 } }));
  });

  it('hides the month selector in the yearly view', async () => {
    const { fixture, el } = await render({ view: 'yearly', year: '2026' });
    await flushYearly(fixture, yearly());

    expect(el.querySelector('select[aria-label=Month]')).toBeNull();
    expect(el.querySelector('select[aria-label=Year]')).not.toBeNull();
  });

  it('shows a friendly message with a retry button when loading fails, and reloads on retry', async () => {
    const { fixture, el } = await render({ view: 'monthly', year: '2026', month: '3' });
    http.expectOne((r) => r.url === `${environment.apiUrl}/summary/monthly`).flush({ detail: 'Boom' }, { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();

    expect(el.querySelector('.alert-danger')?.textContent).toContain('The server ran into a problem');
    el.querySelector<HTMLButtonElement>('.alert-danger button')!.click();
    await fixture.whenStable();

    await flushMonthly(fixture, monthly());
    expect(el.querySelector('.alert-danger')).toBeNull();
    expect(el.textContent).toContain('Total spent');
  });

  it('opens on the yearly view when the route says so (the Summary page)', async () => {
    const { fixture } = await render({ defaultView: 'yearly', year: '2026' });

    http.expectNone((r) => r.url === `${environment.apiUrl}/summary/monthly`);
    await flushYearly(fixture, yearly());
  });
});

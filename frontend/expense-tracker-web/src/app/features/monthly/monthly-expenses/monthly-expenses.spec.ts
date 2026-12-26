import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentRef } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { environment } from '../../../../environments/environment';
import { MonthlyReport } from '../../../core/models/expense.models';
import { MonthlyExpenses } from './monthly-expenses';

const categories = [
  { id: 1, name: 'Food', isSystem: true },
  { id: 9, name: 'Travel', isSystem: true },
];

const report = (overrides: Partial<MonthlyReport> = {}): MonthlyReport => ({
  year: 2026,
  month: 3,
  categoryId: null,
  totalAmount: 1500.5,
  expenseCount: 2,
  categoryBreakdown: [
    { categoryId: 9, categoryName: 'Travel', total: 1000, count: 1, percentage: 66.6 },
    { categoryId: 1, categoryName: 'Food', total: 500.5, count: 1, percentage: 33.4 },
  ],
  dailyBreakdown: [
    { date: '2026-03-01', total: 0, count: 0 },
    { date: '2026-03-05', total: 1000, count: 1 },
    { date: '2026-03-09', total: 500.5, count: 1 },
  ],
  expenses: [
    { expenseId: 'a', title: 'Flight', description: null, amount: 1000, categoryId: 9, categoryName: 'Travel', expenseDate: '2026-03-05', paymentMethod: 'Upi', notes: null, createdAt: '', updatedAt: '' },
    { expenseId: 'b', title: 'Dinner', description: null, amount: 500.5, categoryId: 1, categoryName: 'Food', expenseDate: '2026-03-09', paymentMethod: 'Cash', notes: null, createdAt: '', updatedAt: '' },
  ],
  ...overrides,
});

describe('MonthlyExpenses', () => {
  let http: HttpTestingController;
  let navigate: ReturnType<typeof vi.spyOn>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [MonthlyExpenses],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
    http = TestBed.inject(HttpTestingController);
    navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
  });

  const isMonthly = (r: { url: string }) => r.url === `${environment.apiUrl}/expenses/monthly`;

  async function render(inputs: Record<string, string> = { year: '2026', month: '3' }, data: MonthlyReport = report()) {
    const fixture = TestBed.createComponent(MonthlyExpenses);
    for (const [name, value] of Object.entries(inputs)) {
      (fixture.componentRef as ComponentRef<MonthlyExpenses>).setInput(name, value);
    }
    await fixture.whenStable();
    http.expectOne(`${environment.apiUrl}/categories`).flush(categories);
    const req = http.expectOne(isMonthly);
    req.flush(data);
    await fixture.whenStable();
    return { fixture, el: fixture.nativeElement as HTMLElement, request: req.request };
  }

  it('requests the month and category from the URL and shows totals, breakdown and expenses', async () => {
    const { el, request } = await render({ year: '2026', month: '3', category: '9' });

    expect(request.params.get('year')).toBe('2026');
    expect(request.params.get('month')).toBe('3');
    expect(request.params.get('categoryId')).toBe('9');
    expect(el.querySelector('h2')?.textContent).toContain('March 2026');
    expect(el.querySelector('[data-testid=total]')?.textContent).toContain('1,500.50');
    expect(el.querySelector('[data-testid=count]')?.textContent?.trim()).toBe('2');
    expect(el.textContent).toContain('Travel');
    expect(el.querySelectorAll('tbody tr').length).toBe(2);
    // Only days with spending are listed in the daily card.
    expect(el.textContent).not.toContain('Sun, 1 Mar');
  });

  it('falls back to the current month when the URL has no valid month', async () => {
    const now = new Date();
    const { request } = await render({ year: 'abc', month: '99' });

    expect(request.params.get('year')).toBe(String(now.getFullYear()));
    expect(request.params.get('month')).toBe(String(now.getMonth() + 1));
  });

  it('moves to the next month, rolling over the year in December', async () => {
    const { el } = await render({ year: '2026', month: '12' }, report({ year: 2026, month: 12 }));

    el.querySelector<HTMLButtonElement>('[aria-label="Next month"]')!.click();

    expect(navigate).toHaveBeenCalledWith([], expect.objectContaining({ queryParams: { year: 2027, month: 1, category: null } }));
  });

  it('moves to the previous month, rolling back into the previous year in January', async () => {
    const { el } = await render({ year: '2026', month: '1' }, report({ year: 2026, month: 1 }));

    el.querySelector<HTMLButtonElement>('[aria-label="Previous month"]')!.click();

    expect(navigate).toHaveBeenCalledWith([], expect.objectContaining({ queryParams: { year: 2025, month: 12, category: null } }));
  });

  it('keeps the category when changing month', async () => {
    const { el } = await render({ year: '2026', month: '3', category: '1' });

    el.querySelector<HTMLButtonElement>('[aria-label="Next month"]')!.click();

    expect(navigate).toHaveBeenCalledWith([], expect.objectContaining({ queryParams: { year: 2026, month: 4, category: 1 } }));
  });

  it('filters by a category when its row is clicked, and clears it when clicked again', async () => {
    const { el } = await render({ year: '2026', month: '3', category: '9' });
    const rows = el.querySelectorAll<HTMLButtonElement>('.list-group-item button');

    rows[1].click(); // Food
    expect(navigate).toHaveBeenLastCalledWith([], expect.objectContaining({ queryParams: { year: 2026, month: 3, category: 1 } }));

    rows[0].click(); // Travel is already selected -> clear
    expect(navigate).toHaveBeenLastCalledWith([], expect.objectContaining({ queryParams: { year: 2026, month: 3, category: null } }));
  });

  it('shows an empty state with an add button when the month has no expenses', async () => {
    const { el } = await render(
      { year: '2026', month: '8' },
      report({ month: 8, totalAmount: 0, expenseCount: 0, categoryBreakdown: [], dailyBreakdown: [], expenses: [] }),
    );

    expect(el.textContent).toContain('No expenses in August 2026');
    expect(el.querySelector('a[href="/expenses/new"]')).not.toBeNull();
    expect(el.querySelector('table')).toBeNull();
  });

  it('shows a filter-specific message when the category has nothing but the month does', async () => {
    const { el } = await render(
      { year: '2026', month: '3', category: '9' },
      report({ categoryId: 9, totalAmount: 0, expenseCount: 0, expenses: [], dailyBreakdown: [] }),
    );

    expect(el.textContent).toContain('Travel expenses in March 2026');
    expect(el.textContent).toContain('Show all categories');
  });

  it('shows a friendly message with a retry button when loading fails, and reloads on retry', async () => {
    const fixture = TestBed.createComponent(MonthlyExpenses);
    (fixture.componentRef as ComponentRef<MonthlyExpenses>).setInput('year', '2026');
    (fixture.componentRef as ComponentRef<MonthlyExpenses>).setInput('month', '3');
    await fixture.whenStable();
    http.expectOne(`${environment.apiUrl}/categories`).flush(categories);
    http.expectOne(isMonthly).flush({ detail: 'Boom' }, { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;

    expect(el.querySelector('.alert-danger')?.textContent).toContain('The server ran into a problem');

    el.querySelector<HTMLButtonElement>('.alert-danger button')!.click();
    await fixture.whenStable();
    http.expectOne(isMonthly).flush(report());
    await fixture.whenStable();

    expect(el.querySelector('.alert-danger')).toBeNull();
    expect(el.querySelector('[data-testid=total]')).not.toBeNull();
  });
});

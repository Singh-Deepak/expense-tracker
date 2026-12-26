import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { environment } from '../../../../environments/environment';
import { Expense } from '../../../core/models/expense.models';
import { ExpenseList } from './expense-list';

const expense = (id: string, title: string): Expense => ({
  expenseId: id, title, description: null, amount: 10, categoryId: 1, categoryName: 'Food',
  expenseDate: '2026-03-15', paymentMethod: 'Cash', notes: null, createdAt: '', updatedAt: '',
});

const pageOf = (items: Expense[], overrides: Partial<{ page: number; pageSize: number; totalCount: number; totalPages: number }> = {}) => ({
  items, page: 1, pageSize: 10, totalCount: items.length, totalPages: 1, ...overrides,
});

const wait = (ms: number) => new Promise((resolve) => setTimeout(resolve, ms));

// Filters, sorting and paging: every control must turn into the right query for the API.
describe('ExpenseList filters, sorting and paging', () => {
  let http: HttpTestingController;
  const isList = (r: { url: string }) => r.url === `${environment.apiUrl}/expenses`;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ExpenseList],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
    http = TestBed.inject(HttpTestingController);
  });

  async function render(first = pageOf([expense('1', 'Groceries')])) {
    const fixture = TestBed.createComponent(ExpenseList);
    await fixture.whenStable();
    http.expectOne(`${environment.apiUrl}/categories`).flush([
      { id: 1, name: 'Food', sortOrder: 0, expenseCount: 0 },
      { id: 2, name: 'Rent', sortOrder: 1, expenseCount: 0 },
    ]);
    http.expectOne(isList).flush(first);
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;

    const change = (selector: string, value: string, event = 'input') => {
      const control = el.querySelector<HTMLInputElement | HTMLSelectElement>(selector)!;
      control.value = value;
      control.dispatchEvent(new Event(event));
    };
    // The next list request, answered with the given page. A change first has to be picked up by Angular,
    // which then sends the request, so wait for that before looking for it.
    const answer = async (response = pageOf([expense('1', 'Groceries')])) => {
      await fixture.whenStable();
      const req = http.expectOne(isList);
      req.flush(response);
      await fixture.whenStable();
      return req.request;
    };
    return { fixture, el, change, answer };
  }

  it('waits for a pause in typing, then searches from page 1', async () => {
    const { fixture, change, answer } = await render();

    change('#search', 'gro');
    change('#search', 'groc');
    await wait(100);
    http.expectNone(isList); // still typing

    await wait(300);
    await fixture.whenStable();
    const request = await answer();

    expect(request.params.get('search')).toBe('groc');
    expect(request.params.get('page')).toBe('1');
  });

  it('filters by category', async () => {
    const { change, answer } = await render();

    change('#categoryId', '2', 'change');
    await wait(350);

    expect((await answer()).params.get('categoryId')).toBe('2');
  });

  it('filters by date range', async () => {
    const { change, answer } = await render();

    change('#dateFrom', '2026-03-01');
    change('#dateTo', '2026-03-31');
    await wait(350);
    const request = await answer();

    expect(request.params.get('dateFrom')).toBe('2026-03-01');
    expect(request.params.get('dateTo')).toBe('2026-03-31');
  });

  it('refuses an end date before the start date and keeps the current results', async () => {
    const { fixture, el, change } = await render();

    change('#dateFrom', '2026-03-31');
    change('#dateTo', '2026-03-01');
    await wait(350);
    await fixture.whenStable();

    http.expectNone(isList);
    expect(el.textContent).toContain('The end date must be on or after the start date.');
    expect(el.querySelectorAll('tbody tr').length).toBe(1);
  });

  it('shows a filtered empty state and clears every filter with one click', async () => {
    const { fixture, el, change, answer } = await render();
    change('#search', 'nothing like this');
    await wait(350);
    await answer(pageOf([]));

    expect(el.textContent).toContain('No expenses match your filters');

    el.querySelector<HTMLButtonElement>('.card-body button.btn-outline-secondary')!.click();
    await wait(350);
    await fixture.whenStable();
    const request = await answer();

    expect(request.params.has('search')).toBe(false);
    expect(el.querySelector<HTMLInputElement>('#search')!.value).toBe('');
  });

  it('changes the page size and goes back to page 1', async () => {
    const { change, answer } = await render(pageOf([expense('1', 'A')], { page: 2, totalCount: 30, totalPages: 3 }));

    change('select.form-select-sm', '25', 'change');
    const request = await answer(pageOf([expense('1', 'A')], { pageSize: 25 }));

    expect(request.params.get('pageSize')).toBe('25');
    expect(request.params.get('page')).toBe('1');
  });

  it('shows the visible range and page buttons, and moves between pages', async () => {
    const { fixture, el, answer } = await render(pageOf([expense('1', 'A')], { totalCount: 25, totalPages: 3 }));

    expect(el.textContent).toContain('Showing 1-10 of 25');
    const labels = [...el.querySelectorAll('.pagination .page-link')].map((b) => b.textContent?.trim());
    expect(labels).toEqual(['Previous', '1', '2', '3', 'Next']);
    expect(el.querySelector('.pagination .page-item')!.classList).toContain('disabled'); // Previous on page 1

    [...el.querySelectorAll<HTMLButtonElement>('.pagination .page-link')].find((b) => b.textContent?.trim() === 'Next')!.click();
    const request = await answer(pageOf([expense('2', 'B')], { page: 2, totalCount: 25, totalPages: 3 }));
    await fixture.whenStable();

    expect(request.params.get('page')).toBe('2');
    expect(el.textContent).toContain('Showing 11-20 of 25');
  });

  it('sorts by date and amount, flipping the direction on a second click', async () => {
    const { fixture, el, answer } = await render();
    const header = (index: number) => el.querySelectorAll<HTMLButtonElement>('thead button')[index];
    expect(header(0).textContent).toContain('▼'); // newest first by default

    header(0).click();
    expect((await answer()).params.get('sortDirection')).toBe('asc');
    await fixture.whenStable();
    expect(header(0).textContent).toContain('▲');

    header(1).click();
    const request = await answer();
    expect(request.params.get('sortBy')).toBe('amount');
    expect(request.params.get('sortDirection')).toBe('desc');
  });

  it('steps back to the last page when the current page no longer exists', async () => {
    const { fixture, el, answer } = await render(pageOf([expense('1', 'A')], { totalCount: 11, totalPages: 2 }));
    [...el.querySelectorAll<HTMLButtonElement>('.pagination .page-link')].find((b) => b.textContent?.trim() === '2')!.click();
    await answer(pageOf([], { page: 2, totalCount: 10, totalPages: 1 })); // the only row of page 2 was deleted

    const request = await answer(pageOf([expense('1', 'A')], { totalCount: 10, totalPages: 1 }));
    await fixture.whenStable();

    expect(request.params.get('page')).toBe('1');
    expect(el.querySelectorAll('tbody tr').length).toBe(1);
  });
});

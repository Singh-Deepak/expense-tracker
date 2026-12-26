import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { environment } from '../../../../environments/environment';
import { Expense } from '../../../core/models/expense.models';
import { ToastService } from '../../../core/services/toast.service';
import { ExpenseList } from './expense-list';

const expense = (id: string, title: string, amount: number): Expense => ({
  expenseId: id,
  title,
  description: null,
  amount,
  categoryId: 1,
  categoryName: 'Food',
  expenseDate: '2026-03-15',
  paymentMethod: 'Cash',
  notes: null,
  createdAt: '2026-03-15T00:00:00Z',
  updatedAt: '2026-03-15T00:00:00Z',
});

const page = (items: Expense[], totalCount = items.length) => ({
  items,
  page: 1,
  pageSize: 10,
  totalCount,
  totalPages: Math.ceil(totalCount / 10),
});

describe('ExpenseList', () => {
  let http: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ExpenseList],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
    http = TestBed.inject(HttpTestingController);
  });

  const isList = (r: { url: string }) => r.url === `${environment.apiUrl}/expenses`;

  async function render(items: Expense[]) {
    const fixture = TestBed.createComponent(ExpenseList);
    await fixture.whenStable();
    http.expectOne(`${environment.apiUrl}/categories`).flush([{ id: 1, name: 'Food', isSystem: true }]);
    http.expectOne(isList).flush(page(items));
    await fixture.whenStable();
    return { fixture, el: fixture.nativeElement as HTMLElement };
  }

  it('shows a row per expense with its formatted amount', async () => {
    const { el } = await render([expense('1', 'Groceries', 1234.5), expense('2', 'Bus pass', 40)]);

    const rows = el.querySelectorAll('tbody tr');
    expect(rows.length).toBe(2);
    expect(rows[0].textContent).toContain('Groceries');
    expect(rows[0].textContent).toContain('1,234.50');
  });

  it('shows the first-run empty state when there are no expenses', async () => {
    const { el } = await render([]);

    expect(el.textContent).toContain('No expenses yet');
  });

  it('asks for confirmation, then deletes and reloads', async () => {
    const { fixture, el } = await render([expense('1', 'Groceries', 10)]);

    el.querySelector<HTMLButtonElement>('button.btn-outline-danger')!.click();
    await fixture.whenStable();
    expect(el.querySelector('app-confirm-dialog')).not.toBeNull();
    http.expectNone(`${environment.apiUrl}/expenses/1`);

    el.querySelector<HTMLButtonElement>('.modal-footer .btn-danger')!.click();
    await fixture.whenStable();
    http.expectOne(`${environment.apiUrl}/expenses/1`).flush(null);
    await fixture.whenStable();

    http.expectOne(isList).flush(page([]));
    await fixture.whenStable();
    expect(TestBed.inject(ToastService).toasts().map((t) => t.message)).toContain('"Groceries" was deleted.');
  });

  it('shows an error toast and keeps the list when deleting fails', async () => {
    const { fixture, el } = await render([expense('1', 'Groceries', 10)]);

    el.querySelector<HTMLButtonElement>('button.btn-outline-danger')!.click();
    await fixture.whenStable();
    el.querySelector<HTMLButtonElement>('.modal-footer .btn-danger')!.click();
    await fixture.whenStable();
    http.expectOne(`${environment.apiUrl}/expenses/1`).flush({}, { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();

    const toast = TestBed.inject(ToastService).toasts()[0];
    expect(toast.type).toBe('danger');
    expect(toast.message).toContain('server ran into a problem');
    expect(el.querySelector('app-confirm-dialog')).toBeNull();
    expect(el.querySelectorAll('tbody tr').length).toBe(1);
  });

  it('shows an error with a retry button when the list cannot be loaded', async () => {
    const fixture = TestBed.createComponent(ExpenseList);
    await fixture.whenStable();
    http.expectOne(`${environment.apiUrl}/categories`).flush([]);
    http.expectOne(isList).flush({}, { status: 0, statusText: 'Unknown Error' });
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;

    expect(el.querySelector('.alert-danger')?.textContent).toContain('Cannot reach the server');

    el.querySelector<HTMLButtonElement>('.alert-danger button')!.click();
    await fixture.whenStable();
    http.expectOne(isList).flush(page([expense('1', 'Groceries', 10)]));
    await fixture.whenStable();

    expect(el.querySelector('.alert-danger')).toBeNull();
    expect(el.querySelectorAll('tbody tr').length).toBe(1);
  });

  it('sorts by amount when the Amount header is clicked', async () => {
    const { fixture, el } = await render([expense('1', 'Groceries', 10)]);

    el.querySelectorAll<HTMLButtonElement>('thead button')[1].click();
    await fixture.whenStable();

    const req = http.expectOne(isList);
    expect(req.request.params.get('sortBy')).toBe('amount');
    expect(req.request.params.get('sortDirection')).toBe('desc');
    req.flush(page([expense('1', 'Groceries', 10)]));
  });
});

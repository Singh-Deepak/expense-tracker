import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '../../../environments/environment';
import { ExpenseQuery } from '../models/expense.models';
import { ExpenseService } from './expense.service';

describe('ExpenseService', () => {
  let service: ExpenseService;
  let http: HttpTestingController;
  const baseQuery: ExpenseQuery = { sortBy: 'date', sortDirection: 'desc', page: 1, pageSize: 10 };

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(ExpenseService);
    http = TestBed.inject(HttpTestingController);
  });

  it('sends only the paging and sorting parameters when no filters are set', () => {
    service.list(baseQuery).subscribe();

    const req = http.expectOne((r) => r.url === `${environment.apiUrl}/expenses`);
    expect(req.request.params.keys().sort()).toEqual(['page', 'pageSize', 'sortBy', 'sortDirection']);
    req.flush({ items: [], page: 1, pageSize: 10, totalCount: 0, totalPages: 0 });
  });

  it('includes filters that have a value', () => {
    service.list({ ...baseQuery, search: 'rent', categoryId: 8, dateFrom: '2026-01-01', dateTo: '2026-01-31' }).subscribe();

    const req = http.expectOne((r) => r.url === `${environment.apiUrl}/expenses`);
    expect(req.request.params.get('search')).toBe('rent');
    expect(req.request.params.get('categoryId')).toBe('8');
    expect(req.request.params.get('dateFrom')).toBe('2026-01-01');
    expect(req.request.params.get('dateTo')).toBe('2026-01-31');
    req.flush({ items: [], page: 1, pageSize: 10, totalCount: 0, totalPages: 0 });
  });

  it('uses PUT for updates and DELETE for removal', () => {
    const request = { title: 'T', description: null, amount: 1, categoryId: 1, expenseDate: '2026-01-01', paymentMethod: 'Cash' as const, notes: null };

    service.update('abc', request).subscribe();
    const put = http.expectOne(`${environment.apiUrl}/expenses/abc`);
    expect(put.request.method).toBe('PUT');
    put.flush({});

    service.delete('abc').subscribe();
    const del = http.expectOne(`${environment.apiUrl}/expenses/abc`);
    expect(del.request.method).toBe('DELETE');
    del.flush(null);
  });
});

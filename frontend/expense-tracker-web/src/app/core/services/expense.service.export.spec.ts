import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '../../../environments/environment';
import { getErrorMessage } from '../models/api-error';
import { ExpenseService } from './expense.service';

describe('ExpenseService.export', () => {
  let service: ExpenseService;
  let http: HttpTestingController;
  const url = `${environment.apiUrl}/expenses/export`;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(ExpenseService);
    http = TestBed.inject(HttpTestingController);
  });

  it('sends the format, and only the filters that have a value (never paging)', () => {
    service.export({ search: 'rent', categoryId: 8, dateFrom: '2026-01-01', sortBy: 'amount', sortDirection: 'asc' }, 'csv').subscribe();

    const req = http.expectOne((r) => r.url === url);
    expect(req.request.method).toBe('GET');
    expect(req.request.responseType).toBe('blob');
    expect(req.request.params.keys().sort()).toEqual(['categoryId', 'dateFrom', 'format', 'search', 'sortBy', 'sortDirection']);
    expect(req.request.params.get('format')).toBe('csv');
    req.flush(new Blob(['x']));
  });

  it('only sends the format when there are no filters', () => {
    service.export({}, 'xlsx').subscribe();

    const req = http.expectOne((r) => r.url === url);
    expect(req.request.params.keys()).toEqual(['format']);
    req.flush(new Blob(['x']));
  });

  it('returns the file with the name from Content-Disposition', () => {
    let name = '';
    service.export({}, 'xlsx').subscribe((file) => (name = file.fileName));

    http.expectOne((r) => r.url === url).flush(new Blob(['x']), { headers: { 'Content-Disposition': 'attachment; filename=expenses-20260315.xlsx' } });

    expect(name).toBe('expenses-20260315.xlsx');
  });

  it('falls back to a generic name when the header is not readable', () => {
    let name = '';
    service.export({}, 'csv').subscribe((file) => (name = file.fileName));

    http.expectOne((r) => r.url === url).flush(new Blob(['x']));

    expect(name).toBe('expenses.csv');
  });

  it('turns a JSON error that arrived as a Blob back into a readable message', async () => {
    const problem = { title: 'Validation failed', status: 400, errors: { filters: ['Too many expenses. Narrow the filters.'] } };
    const failure = new Promise<unknown>((resolve) => service.export({}, 'xlsx').subscribe({ error: resolve }));

    http.expectOne((r) => r.url === url).flush(new Blob([JSON.stringify(problem)]), { status: 400, statusText: 'Bad Request' });

    expect(getErrorMessage(await failure)).toBe('Too many expenses. Narrow the filters.');
  });

  it('keeps the status of an error whose body is not JSON', async () => {
    const failure = new Promise<unknown>((resolve) => service.export({}, 'xlsx').subscribe({ error: resolve }));

    http.expectOne((r) => r.url === url).flush(new Blob(['<html>']), { status: 429, statusText: 'Too Many Requests' });

    expect(getErrorMessage(await failure)).toContain('Too many requests');
  });
});

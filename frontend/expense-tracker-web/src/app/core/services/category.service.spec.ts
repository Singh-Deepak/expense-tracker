import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '../../../environments/environment';
import { Category } from '../models/expense.models';
import { CategoryService } from './category.service';

const url = `${environment.apiUrl}/categories`;

const categories = (...names: string[]): Category[] => names.map((name, i) => ({ id: i + 1, name, sortOrder: i, expenseCount: 0 }));

describe('CategoryService', () => {
  let service: CategoryService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(CategoryService);
    http = TestBed.inject(HttpTestingController);
  });

  const load = (...names: string[]) => {
    service.ensureLoaded();
    http.expectOne(url).flush(categories(...names));
  };

  it('loads once, however many screens ask', () => {
    service.ensureLoaded();
    expect(service.status()).toBe('loading');
    http.expectOne(url).flush(categories('Food', 'Rent'));

    service.ensureLoaded();
    service.ensureLoaded();

    http.expectNone(url);
    expect(service.status()).toBe('ready');
    expect(service.categories().map((c) => c.name)).toEqual(['Food', 'Rent']);
  });

  it('retries after an error the next time a screen asks', () => {
    service.ensureLoaded();
    http.expectOne(url).error(new ProgressEvent('error'));
    expect(service.status()).toBe('error');

    service.ensureLoaded();
    http.expectOne(url).flush(categories('Food'));

    expect(service.status()).toBe('ready');
  });

  it('keeps the list visible while refreshing', () => {
    load('Food');

    service.reload();

    expect(service.status()).toBe('loading');
    expect(service.categories().length).toBe(1);
    http.expectOne(url).flush(categories('Food', 'Rent'));
  });

  it('adds a created category to the end of the list', () => {
    load('Food');

    service.create('Pets').subscribe();
    const req = http.expectOne(url);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ name: 'Pets' });
    req.flush({ id: 9, name: 'Pets', sortOrder: 1, expenseCount: 0 });

    expect(service.categories().map((c) => c.name)).toEqual(['Food', 'Pets']);
  });

  it('replaces a renamed category in place', () => {
    load('Food', 'Rent');

    service.update(1, 'Groceries').subscribe();
    const req = http.expectOne(`${url}/1`);
    expect(req.request.method).toBe('PUT');
    req.flush({ id: 1, name: 'Groceries', sortOrder: 0, expenseCount: 4 });

    expect(service.categories().map((c) => [c.name, c.expenseCount])).toEqual([['Groceries', 4], ['Rent', 0]]);
  });

  it('removes a deleted category', () => {
    load('Food', 'Rent');

    service.remove(1).subscribe();
    const req = http.expectOne(`${url}/1`);
    expect(req.request.method).toBe('DELETE');
    req.flush(null);

    expect(service.categories().map((c) => c.name)).toEqual(['Rent']);
  });

  it('shows a new order immediately and then uses the saved order from the server', () => {
    load('Food', 'Rent', 'Travel');

    service.reorder([3, 1, 2]).subscribe();
    expect(service.categories().map((c) => c.name)).toEqual(['Travel', 'Food', 'Rent']); // before the response
    expect(service.categories().map((c) => c.sortOrder)).toEqual([0, 1, 2]);

    const req = http.expectOne(`${url}/order`);
    expect(req.request.method).toBe('PUT');
    expect(req.request.body).toEqual({ categoryIds: [3, 1, 2] });
    req.flush([...categories('Travel', 'Food', 'Rent')]);

    expect(service.categories().map((c) => c.name)).toEqual(['Travel', 'Food', 'Rent']);
  });

  it('puts the old order back and reports the error when saving fails', () => {
    load('Food', 'Rent');
    const failed = vi.fn();

    service.reorder([2, 1]).subscribe({ error: failed });
    http.expectOne(`${url}/order`).flush({}, { status: 500, statusText: 'Server Error' });

    expect(failed).toHaveBeenCalled();
    expect(service.categories().map((c) => c.name)).toEqual(['Food', 'Rent']);
  });

  it('forgets everything on reset, and ignores a response that arrives afterwards', () => {
    load('Food');
    service.reload();

    service.reset();
    http.expectOne(url).flush(categories('Someone else\'s category'));

    expect(service.categories()).toEqual([]);
    expect(service.status()).toBe('idle');
  });
});

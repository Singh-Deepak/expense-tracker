import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { catchError, from, map, Observable, switchMap, throwError } from 'rxjs';
import { environment } from '../../../environments/environment';
import { fileNameFromDisposition } from '../../shared/utils/file-download';
import {
  Expense,
  ExpenseFilter,
  ExpenseQuery,
  ExpenseRequest,
  ExportedFile,
  ExportFormat,
  MonthlyReport,
  PagedResult,
} from '../models/expense.models';

@Injectable({ providedIn: 'root' })
export class ExpenseService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl}/expenses`;

  list(query: ExpenseQuery): Observable<PagedResult<Expense>> {
    let params = new HttpParams()
      .set('sortBy', query.sortBy)
      .set('sortDirection', query.sortDirection)
      .set('page', query.page)
      .set('pageSize', query.pageSize);

    // Optional filters are only sent when they have a value.
    if (query.search) params = params.set('search', query.search);
    if (query.categoryId) params = params.set('categoryId', query.categoryId);
    if (query.dateFrom) params = params.set('dateFrom', query.dateFrom);
    if (query.dateTo) params = params.set('dateTo', query.dateTo);

    return this.http.get<PagedResult<Expense>>(this.baseUrl, { params });
  }

  get(id: string): Observable<Expense> {
    return this.http.get<Expense>(`${this.baseUrl}/${id}`);
  }

  getMonthly(year: number, month: number, categoryId?: number): Observable<MonthlyReport> {
    let params = new HttpParams().set('year', year).set('month', month);
    if (categoryId) params = params.set('categoryId', categoryId);

    return this.http.get<MonthlyReport>(`${this.baseUrl}/monthly`, { params });
  }

  create(request: ExpenseRequest): Observable<Expense> {
    return this.http.post<Expense>(this.baseUrl, request);
  }

  update(id: string, request: ExpenseRequest): Observable<Expense> {
    return this.http.put<Expense>(`${this.baseUrl}/${id}`, request);
  }

  delete(id: string): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/${id}`);
  }

  // Downloads every expense matching the filters (no paging) as a file.
  export(filter: ExpenseFilter, format: ExportFormat): Observable<ExportedFile> {
    let params = new HttpParams().set('format', format);
    if (filter.sortBy) params = params.set('sortBy', filter.sortBy);
    if (filter.sortDirection) params = params.set('sortDirection', filter.sortDirection);
    if (filter.search) params = params.set('search', filter.search);
    if (filter.categoryId) params = params.set('categoryId', filter.categoryId);
    if (filter.dateFrom) params = params.set('dateFrom', filter.dateFrom);
    if (filter.dateTo) params = params.set('dateTo', filter.dateTo);

    return this.http.get(`${this.baseUrl}/export`, { params, observe: 'response', responseType: 'blob' }).pipe(
      map((response) => ({
        blob: response.body as Blob,
        fileName: fileNameFromDisposition(response.headers.get('Content-Disposition'), `expenses.${format}`),
      })),
      catchError((error: unknown) => from(readBlobError(error)).pipe(switchMap((e) => throwError(() => e)))),
    );
  }
}

// With responseType 'blob' even an error body arrives as a Blob. Turn it back into JSON so the usual
// error handling (getErrorMessage) can read the server's message.
async function readBlobError(error: unknown): Promise<unknown> {
  if (!(error instanceof HttpErrorResponse) || !(error.error instanceof Blob)) {
    return error;
  }
  let body: unknown = null;
  try {
    body = JSON.parse(await error.error.text());
  } catch {
    // not JSON: keep the null body
  }
  return new HttpErrorResponse({
    error: body,
    headers: error.headers,
    status: error.status,
    statusText: error.statusText,
    url: error.url ?? undefined,
  });
}

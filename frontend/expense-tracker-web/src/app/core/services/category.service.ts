import { HttpClient } from '@angular/common/http';
import { inject, Injectable, signal } from '@angular/core';
import { catchError, defer, Observable, tap, throwError } from 'rxjs';
import { environment } from '../../../environments/environment';
import { Category } from '../models/expense.models';

export type CategoriesStatus = 'idle' | 'loading' | 'ready' | 'error';

// The signed-in user's categories, kept in memory as signals so every screen (expense form, filters, manager)
// shows the same list and sees renames, additions and reordering immediately.
@Injectable({ providedIn: 'root' })
export class CategoryService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl}/categories`;

  private readonly _categories = signal<Category[]>([]);
  private readonly _status = signal<CategoriesStatus>('idle');

  // Bumped on logout/login so a response that arrives late can never show someone else's categories.
  private generation = 0;

  readonly categories = this._categories.asReadonly();
  readonly status = this._status.asReadonly();

  // Loads once; screens call this freely.
  ensureLoaded(): void {
    if (this._status() === 'idle' || this._status() === 'error') {
      this.reload();
    }
  }

  // Refreshes from the server. The current list stays visible meanwhile.
  reload(): void {
    const generation = this.generation;
    this._status.set('loading');

    this.http.get<Category[]>(this.baseUrl).subscribe({
      next: (list) => {
        if (generation !== this.generation) return;
        this._categories.set(list);
        this._status.set('ready');
      },
      error: () => {
        if (generation !== this.generation) return;
        this._status.set('error');
      },
    });
  }

  // Forgets everything: called when the user signs in or out.
  reset(): void {
    this.generation++;
    this._categories.set([]);
    this._status.set('idle');
  }

  create(name: string): Observable<Category> {
    return this.http.post<Category>(this.baseUrl, { name }).pipe(
      tap((created) => this._categories.update((list) => [...list, created])),
    );
  }

  update(id: number, name: string): Observable<Category> {
    return this.http.put<Category>(`${this.baseUrl}/${id}`, { name }).pipe(
      tap((updated) => this._categories.update((list) => list.map((c) => (c.id === id ? updated : c)))),
    );
  }

  remove(id: number): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/${id}`).pipe(
      tap(() => this._categories.update((list) => list.filter((c) => c.id !== id))),
    );
  }

  // Shows the new order straight away, then saves it. If saving fails the old order comes back.
  reorder(categoryIds: number[]): Observable<Category[]> {
    return defer(() => {
      const previous = this._categories();
      const byId = new Map(previous.map((c) => [c.id, c]));
      this._categories.set(categoryIds.map((id, index) => ({ ...byId.get(id)!, sortOrder: index })));

      return this.http.put<Category[]>(`${this.baseUrl}/order`, { categoryIds }).pipe(
        tap((saved) => this._categories.set(saved)),
        catchError((error: unknown) => {
          this._categories.set(previous);
          return throwError(() => error);
        }),
      );
    });
  }
}

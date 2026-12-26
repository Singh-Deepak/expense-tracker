import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable, toSignal } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { debounceTime, EMPTY, switchMap, tap, catchError } from 'rxjs';
import { environment } from '../../../../environments/environment';
import { getErrorMessage } from '../../../core/models/api-error';
import { Expense, ExpenseQuery, PagedResult, SortField } from '../../../core/models/expense.models';
import { CategoryService } from '../../../core/services/category.service';
import { ExpenseService } from '../../../core/services/expense.service';
import { ToastService } from '../../../core/services/toast.service';
import { ConfirmDialog } from '../../../shared/components/confirm-dialog/confirm-dialog';
import { ErrorAlert } from '../../../shared/components/error-alert/error-alert';
import { ExportMenu } from '../../../shared/components/export-menu/export-menu';
import { Skeleton } from '../../../shared/components/skeleton/skeleton';

const DEFAULT_QUERY: ExpenseQuery = { sortBy: 'date', sortDirection: 'desc', page: 1, pageSize: 10 };

@Component({
  selector: 'app-expense-list',
  imports: [ReactiveFormsModule, RouterLink, CurrencyPipe, DatePipe, ConfirmDialog, ErrorAlert, ExportMenu, Skeleton],
  templateUrl: './expense-list.html',
})
export class ExpenseList {
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly expenseService = inject(ExpenseService);
  private readonly categoryService = inject(CategoryService);
  private readonly toasts = inject(ToastService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly currency = environment.currency;
  protected readonly pageSizes = [10, 25, 50];
  protected readonly categories = this.categoryService.categories;

  // The single source of truth for what the table shows. Changing it reloads the data.
  protected readonly query = signal<ExpenseQuery>(DEFAULT_QUERY);
  private readonly reloadCounter = signal(0);

  protected readonly result = signal<PagedResult<Expense> | null>(null);
  protected readonly loading = signal(true);
  protected readonly loadError = signal<string | null>(null);

  protected readonly pendingDelete = signal<Expense | null>(null);
  protected readonly deleting = signal(false);

  protected readonly filters = this.fb.group({
    search: '',
    categoryId: '',
    dateFrom: '',
    dateTo: '',
  });
  protected readonly invalidDateRange = signal(false);

  protected readonly hasFilters = computed(() => {
    const q = this.query();
    return !!(q.search || q.categoryId || q.dateFrom || q.dateTo);
  });

  protected readonly pageNumbers = computed(() => {
    const result = this.result();
    if (!result) return [];
    const start = Math.max(1, Math.min(result.page - 2, result.totalPages - 4));
    const end = Math.min(result.totalPages, start + 4);
    return Array.from({ length: end - start + 1 }, (_, i) => start + i);
  });

  protected readonly rangeLabel = computed(() => {
    const result = this.result();
    if (!result || result.totalCount === 0) return '';
    const from = (result.page - 1) * result.pageSize + 1;
    const to = Math.min(result.page * result.pageSize, result.totalCount);
    return `Showing ${from}-${to} of ${result.totalCount}`;
  });

  constructor() {
    this.categoryService.ensureLoaded();

    // Typing in the filters waits 300 ms, then resets to page 1 and updates the query.
    this.filters.valueChanges.pipe(debounceTime(300), takeUntilDestroyed()).subscribe((value) => {
      const { search = '', categoryId = '', dateFrom = '', dateTo = '' } = value;
      const invalid = !!dateFrom && !!dateTo && dateFrom > dateTo;
      this.invalidDateRange.set(invalid);
      if (invalid) return;

      this.query.update((q) => ({
        ...q,
        search: search.trim() || undefined,
        categoryId: categoryId ? Number(categoryId) : undefined,
        dateFrom: dateFrom || undefined,
        dateTo: dateTo || undefined,
        page: 1,
      }));
    });

    // switchMap cancels an in-flight request when a newer query arrives, so slow responses can never overwrite fresh ones.
    toObservable(computed(() => ({ query: this.query(), reload: this.reloadCounter() })))
      .pipe(
        tap(() => {
          this.loading.set(true);
          this.loadError.set(null);
        }),
        switchMap(({ query }) =>
          this.expenseService.list(query).pipe(
            catchError((error: unknown) => {
              this.loadError.set(getErrorMessage(error));
              this.loading.set(false);
              return EMPTY;
            }),
          ),
        ),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => {
        // The last item of the last page was removed: step back to the new last page.
        if (result.items.length === 0 && result.page > 1) {
          this.goToPage(Math.max(1, result.totalPages));
          return;
        }
        this.result.set(result);
        this.loading.set(false);
      });
  }

  protected toggleSort(field: SortField): void {
    this.query.update((q) => ({
      ...q,
      sortBy: field,
      sortDirection: q.sortBy === field && q.sortDirection === 'desc' ? 'asc' : 'desc',
      page: 1,
    }));
  }

  protected sortIndicator(field: SortField): string {
    const q = this.query();
    if (q.sortBy !== field) return '';
    return q.sortDirection === 'asc' ? '▲' : '▼';
  }

  protected goToPage(page: number): void {
    this.query.update((q) => ({ ...q, page }));
  }

  protected changePageSize(event: Event): void {
    const pageSize = Number((event.target as HTMLSelectElement).value);
    this.query.update((q) => ({ ...q, pageSize, page: 1 }));
  }

  protected clearFilters(): void {
    this.filters.reset();
  }

  protected askDelete(expense: Expense): void {
    this.pendingDelete.set(expense);
  }

  protected confirmDelete(): void {
    const expense = this.pendingDelete();
    if (!expense) return;

    this.deleting.set(true);
    this.expenseService.delete(expense.expenseId).subscribe({
      next: () => {
        this.deleting.set(false);
        this.pendingDelete.set(null);
        this.toasts.success(`"${expense.title}" was deleted.`);
        this.reloadCounter.update((n) => n + 1);
      },
      error: (error: unknown) => {
        this.deleting.set(false);
        this.pendingDelete.set(null);
        this.toasts.error(getErrorMessage(error));
      },
    });
  }

  protected retry(): void {
    this.reloadCounter.update((n) => n + 1);
  }
}

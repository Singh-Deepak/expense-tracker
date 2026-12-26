import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, computed, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable, toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { catchError, EMPTY, switchMap, tap } from 'rxjs';
import { environment } from '../../../../environments/environment';
import { getErrorMessage } from '../../../core/models/api-error';
import { MonthlyReport } from '../../../core/models/expense.models';
import { CategoryService } from '../../../core/services/category.service';
import { ExpenseService } from '../../../core/services/expense.service';
import { ErrorAlert } from '../../../shared/components/error-alert/error-alert';
import { Skeleton } from '../../../shared/components/skeleton/skeleton';

const MIN_YEAR = 2000;
const MAX_YEAR = 2100;

@Component({
  selector: 'app-monthly-expenses',
  imports: [CurrencyPipe, DatePipe, RouterLink, ErrorAlert, Skeleton],
  templateUrl: './monthly-expenses.html',
})
export class MonthlyExpenses {
  // The selected month and category live in the URL (?year=2026&month=12&category=3),
  // so refresh, back/forward and bookmarks all work. withComponentInputBinding() maps them to these inputs.
  readonly year = input<string>();
  readonly month = input<string>();
  readonly category = input<string>();

  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly expenseService = inject(ExpenseService);
  private readonly categoryService = inject(CategoryService);

  protected readonly currency = environment.currency;
  protected readonly categories = this.categoryService.categories;

  private readonly now = new Date();
  private readonly retryCount = signal(0);

  // Invalid or missing URL values fall back to the current month.
  protected readonly selection = computed(() => {
    const year = parseInt(this.year() ?? '', 10);
    const month = parseInt(this.month() ?? '', 10);
    const valid = year >= MIN_YEAR && year <= MAX_YEAR && month >= 1 && month <= 12;
    const categoryId = parseInt(this.category() ?? '', 10);

    return {
      year: valid ? year : this.now.getFullYear(),
      month: valid ? month : this.now.getMonth() + 1,
      categoryId: categoryId > 0 ? categoryId : undefined,
    };
  });

  protected readonly monthDate = computed(() => new Date(this.selection().year, this.selection().month - 1, 1));
  protected readonly monthInputValue = computed(() => `${this.selection().year}-${String(this.selection().month).padStart(2, '0')}`);
  protected readonly isCurrentMonth = computed(
    () => this.selection().year === this.now.getFullYear() && this.selection().month === this.now.getMonth() + 1,
  );
  protected readonly selectedCategoryName = computed(
    () => this.categories().find((c) => c.id === this.selection().categoryId)?.name ?? null,
  );

  protected readonly report = signal<MonthlyReport | null>(null);
  protected readonly loading = signal(true);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly daysWithSpending = computed(() => this.report()?.dailyBreakdown.filter((d) => d.total > 0) ?? []);
  private readonly maxDailyTotal = computed(() => Math.max(0, ...this.daysWithSpending().map((d) => d.total)));

  constructor() {
    this.categoryService.ensureLoaded();

    // Selecting something new, or pressing "Try again", loads the report again.
    toObservable(computed(() => ({ selection: this.selection(), retry: this.retryCount() })))
      .pipe(
        tap(() => {
          this.loading.set(true);
          this.errorMessage.set(null);
        }),
        switchMap(({ selection: { year, month, categoryId } }) =>
          this.expenseService.getMonthly(year, month, categoryId).pipe(
            catchError((error: unknown) => {
              this.errorMessage.set(getErrorMessage(error));
              this.loading.set(false);
              return EMPTY;
            }),
          ),
        ),
        takeUntilDestroyed(),
      )
      .subscribe((report) => {
        this.report.set(report);
        this.loading.set(false);
      });
  }

  protected retry(): void {
    this.retryCount.update((n) => n + 1);
  }

  protected shiftMonth(delta: number): void {
    const { year, month, categoryId } = this.selection();
    // Date arithmetic handles the December -> January (and back) rollover.
    const target = new Date(year, month - 1 + delta, 1);
    if (target.getFullYear() < MIN_YEAR || target.getFullYear() > MAX_YEAR) return;
    this.navigate(target.getFullYear(), target.getMonth() + 1, categoryId);
  }

  protected goToCurrentMonth(): void {
    this.navigate(this.now.getFullYear(), this.now.getMonth() + 1, this.selection().categoryId);
  }

  protected pickMonth(event: Event): void {
    const [year, month] = (event.target as HTMLInputElement).value.split('-').map(Number);
    if (year >= MIN_YEAR && year <= MAX_YEAR && month >= 1 && month <= 12) {
      this.navigate(year, month, this.selection().categoryId);
    }
  }

  protected selectCategory(categoryId: number | null): void {
    const { year, month } = this.selection();
    // Clicking the active category again clears the filter.
    this.navigate(year, month, categoryId === this.selection().categoryId ? undefined : (categoryId ?? undefined));
  }

  protected onCategorySelect(event: Event): void {
    const value = Number((event.target as HTMLSelectElement).value);
    const { year, month } = this.selection();
    this.navigate(year, month, value > 0 ? value : undefined);
  }

  protected barWidth(total: number): number {
    const max = this.maxDailyTotal();
    return max === 0 ? 0 : Math.max(2, (total / max) * 100);
  }

  private navigate(year: number, month: number, categoryId?: number): void {
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: { year, month, category: categoryId ?? null },
    });
  }
}

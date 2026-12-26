import { Component, computed, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';
import { catchError, EMPTY, map, switchMap, tap } from 'rxjs';
import { getErrorMessage } from '../../core/models/api-error';
import { MonthlySummary, YearlySummary } from '../../core/models/summary.models';
import { AuthService } from '../../core/services/auth.service';
import { SummaryService } from '../../core/services/summary.service';
import { MONTH_NAMES } from '../../shared/utils/formatting';
import { ErrorAlert } from '../../shared/components/error-alert/error-alert';
import { Skeleton } from '../../shared/components/skeleton/skeleton';
import { MonthlySummaryView } from './components/monthly-summary';
import { YearlySummaryView } from './components/yearly-summary';

type View = 'monthly' | 'yearly';

const MIN_YEAR = 2000;
const MAX_YEAR = 2100;

@Component({
  selector: 'app-dashboard',
  imports: [MonthlySummaryView, YearlySummaryView, ErrorAlert, Skeleton],
  templateUrl: './dashboard.html',
})
export class Dashboard {
  // The view, year and month live in the URL (?view=yearly&year=2026&month=12), bound by withComponentInputBinding().
  readonly view = input<string>();
  readonly year = input<string>();
  readonly month = input<string>();

  // Set from the route's `data` (see app.routes.ts): /dashboard opens monthly, /summary opens yearly.
  readonly defaultView = input<string>('monthly');

  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly summaries = inject(SummaryService);

  protected readonly user = inject(AuthService).user;
  protected readonly monthNames = MONTH_NAMES;

  private readonly now = new Date();
  private readonly retryCount = signal(0);

  protected readonly heading = computed(() => (this.defaultView() === 'yearly' ? 'Summary' : 'Dashboard'));

  protected readonly selection = computed(() => {
    const year = parseInt(this.year() ?? '', 10);
    const month = parseInt(this.month() ?? '', 10);
    return {
      view: ((this.view() ?? this.defaultView()) === 'yearly' ? 'yearly' : 'monthly') as View,
      year: year >= MIN_YEAR && year <= MAX_YEAR ? year : this.now.getFullYear(),
      month: month >= 1 && month <= 12 ? month : this.now.getMonth() + 1,
    };
  });

  // Recent years plus next year (future-dated expenses are allowed), always including the selected year.
  protected readonly yearOptions = computed(() => {
    const current = this.now.getFullYear();
    const years = new Set(Array.from({ length: 11 }, (_, i) => current + 1 - i));
    years.add(this.selection().year);
    return [...years].sort((a, b) => b - a);
  });

  protected readonly monthly = signal<MonthlySummary | null>(null);
  protected readonly yearly = signal<YearlySummary | null>(null);
  protected readonly loading = signal(true);
  protected readonly errorMessage = signal<string | null>(null);

  constructor() {
    // Selecting something new, or pressing "Try again", loads the data again.
    toObservable(computed(() => ({ selection: this.selection(), retry: this.retryCount() })))
      .pipe(
        tap(() => {
          this.loading.set(true);
          this.errorMessage.set(null);
        }),
        // switchMap drops the previous request when the selection changes again before it finishes.
        switchMap(({ selection: { view, year, month } }) => {
          // Each branch stores its own result and emits nothing but "done", so both branches have the same type.
          const load$ =
            view === 'yearly'
              ? this.summaries.getYearly(year).pipe(tap((data) => this.yearly.set(data)), map(() => undefined))
              : this.summaries.getMonthly(year, month).pipe(tap((data) => this.monthly.set(data)), map(() => undefined));

          return load$.pipe(
            catchError((error: unknown) => {
              this.errorMessage.set(getErrorMessage(error));
              this.loading.set(false);
              return EMPTY;
            }),
          );
        }),
        takeUntilDestroyed(),
      )
      .subscribe(() => this.loading.set(false));
  }

  protected setView(view: View): void {
    this.navigate({ ...this.selection(), view });
  }

  protected retry(): void {
    this.retryCount.update((n) => n + 1);
  }

  protected onMonthChange(event: Event): void {
    this.navigate({ ...this.selection(), month: Number((event.target as HTMLSelectElement).value) });
  }

  protected onYearChange(event: Event): void {
    this.navigate({ ...this.selection(), year: Number((event.target as HTMLSelectElement).value) });
  }

  private navigate(target: { view: View; year: number; month: number }): void {
    void this.router.navigate([], { relativeTo: this.route, queryParams: target });
  }
}

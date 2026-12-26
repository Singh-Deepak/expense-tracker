import { Component, computed, effect, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { FormControl, NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { catchError, EMPTY, filter, switchMap } from 'rxjs';
import { getErrorMessage } from '../../../core/models/api-error';
import { Category, ExpenseRequest, PAYMENT_METHODS, PaymentMethod } from '../../../core/models/expense.models';
import { CategoryService } from '../../../core/services/category.service';
import { ExpenseService } from '../../../core/services/expense.service';
import { ToastService } from '../../../core/services/toast.service';
import { FieldError } from '../../../shared/components/field-error/field-error';
import { applyServerErrors } from '../../../shared/forms/server-errors';
import { toLocalDateString } from '../../../shared/utils/date';
import { maxDecimals } from '../../../shared/validators/number.validators';
import { CategoryManagerDialog } from '../../categories/category-manager-dialog';

// One form for both "add" (/expenses/new) and "edit" (/expenses/:id/edit).
@Component({
  selector: 'app-expense-form',
  imports: [ReactiveFormsModule, RouterLink, FieldError, CategoryManagerDialog],
  templateUrl: './expense-form.html',
})
export class ExpenseForm {
  // Bound from the :id route parameter by withComponentInputBinding(); undefined on the "new" route.
  readonly id = input<string>();

  private readonly fb = inject(NonNullableFormBuilder);
  private readonly expenseService = inject(ExpenseService);
  private readonly categoryService = inject(CategoryService);
  private readonly toasts = inject(ToastService);
  private readonly router = inject(Router);

  protected readonly isEdit = computed(() => !!this.id());
  protected readonly paymentMethods = PAYMENT_METHODS;
  protected readonly categories = this.categoryService.categories;
  protected readonly categoriesStatus = this.categoryService.status;
  protected readonly manageOpen = signal(false);

  protected readonly form = this.fb.group({
    title: ['', [Validators.required, Validators.maxLength(150)]],
    amount: new FormControl<number | null>(null, [Validators.required, Validators.min(0.01), Validators.max(9_999_999_999.99), maxDecimals(2)]),
    categoryId: new FormControl<number | null>(null, [Validators.required]),
    expenseDate: [toLocalDateString(new Date()), [Validators.required]],
    paymentMethod: ['Cash' as PaymentMethod, [Validators.required]],
    description: ['', [Validators.maxLength(500)]],
    notes: ['', [Validators.maxLength(1000)]],
  });

  protected readonly loading = signal(false);
  protected readonly submitting = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  constructor() {
    this.categoryService.ensureLoaded();

    // If the chosen category disappears (deleted in the manager), clear the choice instead of keeping a stale id.
    effect(() => {
      const ids = new Set(this.categories().map((c) => c.id));
      const selected = this.form.controls.categoryId.value;
      if (this.categoriesStatus() === 'ready' && selected !== null && !ids.has(selected)) {
        this.form.controls.categoryId.setValue(null);
      }
    });

    // In edit mode, load the expense and fill the form once the id is known.
    toObservable(this.id)
      .pipe(
        filter((id): id is string => !!id),
        switchMap((id) => {
          this.loading.set(true);
          return this.expenseService.get(id).pipe(
            catchError((error: unknown) => {
              this.errorMessage.set(getErrorMessage(error));
              this.loading.set(false);
              return EMPTY;
            }),
          );
        }),
        takeUntilDestroyed(),
      )
      .subscribe((expense) => {
        this.form.patchValue({
          title: expense.title,
          amount: expense.amount,
          categoryId: expense.categoryId,
          expenseDate: expense.expenseDate,
          paymentMethod: expense.paymentMethod,
          description: expense.description ?? '',
          notes: expense.notes ?? '',
        });
        this.loading.set(false);
      });
  }

  // A category created in the dialog is selected straight away: the user clearly wants to use it.
  protected onCategoryAdded(category: Category): void {
    this.form.controls.categoryId.setValue(category.id);
    this.form.controls.categoryId.markAsDirty();
  }

  protected submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.submitting.set(true);
    this.errorMessage.set(null);

    const value = this.form.getRawValue();
    const request: ExpenseRequest = {
      title: value.title.trim(),
      amount: value.amount!,
      categoryId: value.categoryId!,
      expenseDate: value.expenseDate,
      paymentMethod: value.paymentMethod,
      description: value.description.trim() || null,
      notes: value.notes.trim() || null,
    };

    const id = this.id();
    const save$ = id ? this.expenseService.update(id, request) : this.expenseService.create(request);

    save$.subscribe({
      next: () => {
        this.toasts.success(id ? 'Expense updated.' : 'Expense added.');
        void this.router.navigate(['/expenses']);
      },
      error: (error: unknown) => {
        this.errorMessage.set(applyServerErrors(this.form, error));
        this.submitting.set(false);
      },
    });
  }
}

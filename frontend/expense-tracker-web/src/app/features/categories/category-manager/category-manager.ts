import { Component, computed, effect, ElementRef, inject, output, signal, viewChild } from '@angular/core';
import { AbstractControl, FormControl, NonNullableFormBuilder, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { getErrorMessage } from '../../../core/models/api-error';
import { Category } from '../../../core/models/expense.models';
import { CategoryService } from '../../../core/services/category.service';
import { ToastService } from '../../../core/services/toast.service';
import { ErrorAlert } from '../../../shared/components/error-alert/error-alert';
import { FieldError } from '../../../shared/components/field-error/field-error';
import { Icon } from '../../../shared/components/icon/icon';
import { Skeleton } from '../../../shared/components/skeleton/skeleton';
import { applyServerErrors } from '../../../shared/forms/server-errors';
import { colorForCategory } from '../../../shared/utils/formatting';
import { notBlank } from '../../../shared/validators/text.validators';

const MAX_NAME_LENGTH = 100;
const MAX_CATEGORIES = 50;

const sameName = (a: string, b: string) => a.trim().toLowerCase() === b.trim().toLowerCase();

// Add, rename, delete and reorder the user's categories. Used on the Categories page and in the expense form's dialog.
@Component({
  selector: 'app-category-manager',
  imports: [ReactiveFormsModule, Icon, FieldError, ErrorAlert, Skeleton],
  templateUrl: './category-manager.html',
})
export class CategoryManager {
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly service = inject(CategoryService);
  private readonly toasts = inject(ToastService);

  // Emits the category that was just created, so a parent (the expense form) can select it.
  readonly added = output<Category>();

  protected readonly categories = this.service.categories;
  protected readonly status = this.service.status;
  protected readonly color = colorForCategory;
  protected readonly maxNameLength = MAX_NAME_LENGTH;
  protected readonly maxCategories = MAX_CATEGORIES;

  protected readonly atLimit = computed(() => this.categories().length >= MAX_CATEGORIES);
  protected readonly onlyOne = computed(() => this.categories().length <= 1);

  protected readonly addForm = this.fb.group({
    name: ['', [Validators.required, notBlank, Validators.maxLength(MAX_NAME_LENGTH), (c: AbstractControl) => this.duplicateOf(c, null)]],
  });

  // True while a request is running: the controls are disabled so changes cannot overlap.
  protected readonly saving = signal(false);
  // Read out by screen readers after every move ("Food moved to position 3 of 10").
  protected readonly announcement = signal('');

  protected readonly editingId = signal<number | null>(null);
  protected readonly editControl = new FormControl('', { nonNullable: true, validators: [Validators.required, notBlank, Validators.maxLength(MAX_NAME_LENGTH)] });
  protected readonly editError = signal<string | null>(null);
  private readonly editInput = viewChild<ElementRef<HTMLInputElement>>('editInput');

  protected readonly confirmDeleteId = signal<number | null>(null);

  protected readonly dragId = signal<number | null>(null);
  protected readonly overId = signal<number | null>(null);

  constructor() {
    this.service.ensureLoaded();

    // When a row switches to edit mode, put the cursor in its input.
    effect(() => {
      const input = this.editInput()?.nativeElement;
      if (input) {
        input.focus();
        input.select();
      }
    });
  }

  protected retry(): void {
    this.service.reload();
  }

  // ---------- Add ----------

  protected submitAdd(): void {
    if (this.addForm.invalid) {
      this.addForm.markAllAsTouched();
      return;
    }

    this.saving.set(true);
    this.service.create(this.addForm.controls.name.value.trim()).subscribe({
      next: (created) => {
        this.saving.set(false);
        this.addForm.reset();
        this.toasts.success(`"${created.name}" was added.`);
        this.added.emit(created);
      },
      error: (error: unknown) => {
        this.saving.set(false);
        const message = applyServerErrors(this.addForm, error);
        if (message) this.toasts.error(message);
      },
    });
  }

  // ---------- Rename ----------

  protected startEdit(category: Category): void {
    this.confirmDeleteId.set(null);
    this.editError.set(null);
    this.editControl.setValue(category.name);
    this.editingId.set(category.id);
  }

  protected cancelEdit(): void {
    this.editingId.set(null);
    this.editError.set(null);
  }

  protected saveEdit(category: Category): void {
    const name = this.editControl.value.trim();

    const problem = this.editControl.invalid
      ? this.editControl.hasError('maxlength') ? `Use at most ${MAX_NAME_LENGTH} characters.` : 'Enter a name.'
      : this.categories().some((c) => c.id !== category.id && sameName(c.name, name))
        ? 'You already have a category with this name.'
        : null;
    if (problem) {
      this.editError.set(problem);
      return;
    }
    if (name === category.name) {
      this.cancelEdit();
      return;
    }

    this.saving.set(true);
    this.service.update(category.id, name).subscribe({
      next: () => {
        this.saving.set(false);
        this.cancelEdit();
        this.toasts.success('Category renamed.');
      },
      error: (error: unknown) => {
        this.saving.set(false);
        this.editError.set(getErrorMessage(error));
      },
    });
  }

  // ---------- Delete ----------

  protected canDelete(category: Category): boolean {
    return category.expenseCount === 0 && !this.onlyOne();
  }

  protected deleteBlockedReason(category: Category): string {
    if (category.expenseCount > 0) {
      const noun = category.expenseCount === 1 ? 'expense uses' : 'expenses use';
      return `${category.expenseCount} ${noun} this category, so it cannot be deleted.`;
    }
    return this.onlyOne() ? 'You need at least one category.' : `Delete ${category.name}`;
  }

  protected askDelete(category: Category): void {
    this.cancelEdit();
    this.confirmDeleteId.set(category.id);
  }

  protected cancelDelete(): void {
    this.confirmDeleteId.set(null);
  }

  protected confirmDelete(category: Category): void {
    this.saving.set(true);
    this.service.remove(category.id).subscribe({
      next: () => {
        this.saving.set(false);
        this.confirmDeleteId.set(null);
        this.toasts.success(`"${category.name}" was deleted.`);
      },
      error: (error: unknown) => {
        this.saving.set(false);
        this.confirmDeleteId.set(null);
        this.toasts.error(getErrorMessage(error));
      },
    });
  }

  // ---------- Reorder (buttons and drag and drop share the same code) ----------

  protected move(category: Category, delta: -1 | 1): void {
    const from = this.categories().findIndex((c) => c.id === category.id);
    this.moveTo(category.id, from + delta);
  }

  protected canDrag(category: Category): 'true' | 'false' {
    return !this.saving() && this.editingId() !== category.id ? 'true' : 'false';
  }

  protected onDragStart(event: DragEvent, category: Category): void {
    this.dragId.set(category.id);
    if (event.dataTransfer) {
      event.dataTransfer.effectAllowed = 'move';
      event.dataTransfer.setData('text/plain', String(category.id)); // Firefox only starts a drag when data is set
    }
  }

  protected onDragOver(event: DragEvent, category: Category): void {
    if (this.dragId() === null) return;
    event.preventDefault(); // allows dropping here
    this.overId.set(category.id);
  }

  protected onDrop(event: DragEvent, target: Category): void {
    event.preventDefault();
    const dragged = this.dragId();
    this.onDragEnd();
    if (dragged === null || dragged === target.id) return;

    this.moveTo(dragged, this.categories().findIndex((c) => c.id === target.id));
  }

  protected onDragEnd(): void {
    this.dragId.set(null);
    this.overId.set(null);
  }

  private moveTo(categoryId: number, toIndex: number): void {
    const ids = this.categories().map((c) => c.id);
    const from = ids.indexOf(categoryId);
    if (from < 0 || toIndex < 0 || toIndex >= ids.length || toIndex === from) return;

    ids.splice(toIndex, 0, ...ids.splice(from, 1));
    const name = this.categories()[from].name;

    this.saving.set(true);
    this.service.reorder(ids).subscribe({
      next: () => {
        this.saving.set(false);
        this.announcement.set(`${name} moved to position ${toIndex + 1} of ${ids.length}.`);
      },
      error: (error: unknown) => {
        this.saving.set(false);
        this.toasts.error(getErrorMessage(error));
      },
    });
  }

  private duplicateOf(control: AbstractControl, ignoreId: number | null): ValidationErrors | null {
    const value = control.value as string;
    return value && this.categories().some((c) => c.id !== ignoreId && sameName(c.name, value)) ? { duplicate: true } : null;
  }
}

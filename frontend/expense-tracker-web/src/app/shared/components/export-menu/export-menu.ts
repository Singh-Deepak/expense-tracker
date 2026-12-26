import { Component, ElementRef, inject, input, signal } from '@angular/core';
import { getErrorMessage } from '../../../core/models/api-error';
import { ExpenseFilter, ExportFormat } from '../../../core/models/expense.models';
import { ExpenseService } from '../../../core/services/expense.service';
import { ToastService } from '../../../core/services/toast.service';
import { FileSaver } from '../../../core/services/file-saver';

// An "Export" dropdown: the user picks Excel or CSV and the file downloads. The filters decide what is included.
@Component({
  selector: 'app-export-menu',
  host: {
    '(document:keydown.escape)': 'open.set(false)',
    '(document:click)': 'closeOnOutsideClick($event)',
    class: 'dropdown d-inline-block',
  },
  template: `
    <button type="button" class="btn btn-outline-secondary dropdown-toggle" aria-haspopup="true" [attr.aria-expanded]="open()"
            [disabled]="busy()" (click)="open.set(!open())">
      @if (busy()) {
        <span class="spinner-border spinner-border-sm me-1" aria-hidden="true"></span>
      }
      {{ busy() ? 'Preparing…' : label() }}
    </button>
    @if (open()) {
      <ul class="dropdown-menu dropdown-menu-end show">
        <li><button type="button" class="dropdown-item" (click)="download('xlsx')">Excel (.xlsx)</button></li>
        <li><button type="button" class="dropdown-item" (click)="download('csv')">CSV (.csv)</button></li>
      </ul>
    }
  `,
})
export class ExportMenu {
  private readonly expenses = inject(ExpenseService);
  private readonly toasts = inject(ToastService);
  private readonly files = inject(FileSaver);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  readonly filter = input<ExpenseFilter>({});
  readonly label = input('Export');

  protected readonly open = signal(false);
  protected readonly busy = signal(false);

  protected download(format: ExportFormat): void {
    this.open.set(false);
    this.busy.set(true);

    this.expenses.export(this.filter(), format).subscribe({
      next: (file) => {
        this.files.save(file.blob, file.fileName);
        this.busy.set(false);
        this.toasts.success(`Exported to ${file.fileName}.`);
      },
      error: (error: unknown) => {
        this.busy.set(false);
        this.toasts.error(getErrorMessage(error));
      },
    });
  }

  protected closeOnOutsideClick(event: Event): void {
    if (this.open() && !this.host.nativeElement.contains(event.target as Node)) {
      this.open.set(false);
    }
  }
}

import { Component, output } from '@angular/core';
import { Category } from '../../core/models/expense.models';
import { CategoryManager } from './category-manager/category-manager';

// The category manager in a modal, so categories can be added and reordered without leaving the expense form.
@Component({
  selector: 'app-category-manager-dialog',
  imports: [CategoryManager],
  host: { '(document:keydown.escape)': 'closed.emit()' },
  template: `
    <div class="modal-backdrop fade show"></div>
    <div class="modal d-block" tabindex="-1" role="dialog" aria-modal="true" aria-labelledby="category-dialog-title" (click)="closed.emit()">
      <div class="modal-dialog modal-dialog-centered modal-dialog-scrollable" (click)="$event.stopPropagation()">
        <div class="modal-content">
          <div class="modal-header">
            <h2 class="modal-title h5" id="category-dialog-title">Manage categories</h2>
            <button type="button" class="btn-close" aria-label="Close" (click)="closed.emit()"></button>
          </div>
          <div class="modal-body">
            <app-category-manager (added)="added.emit($event)" />
          </div>
          <div class="modal-footer">
            <button type="button" class="btn btn-primary" (click)="closed.emit()">Done</button>
          </div>
        </div>
      </div>
    </div>
  `,
})
export class CategoryManagerDialog {
  readonly closed = output();
  readonly added = output<Category>();
}

import { Component, input, output } from '@angular/core';

// A reusable confirmation modal built from Bootstrap's modal CSS (no Bootstrap JavaScript needed).
@Component({
  selector: 'app-confirm-dialog',
  host: { '(document:keydown.escape)': 'cancelled.emit()' },
  template: `
    <div class="modal-backdrop fade show"></div>
    <div class="modal d-block" tabindex="-1" role="dialog" aria-modal="true" (click)="cancelled.emit()">
      <div class="modal-dialog modal-dialog-centered" (click)="$event.stopPropagation()">
        <div class="modal-content">
          <div class="modal-header">
            <h2 class="modal-title h5">{{ title() }}</h2>
            <button type="button" class="btn-close" aria-label="Close" (click)="cancelled.emit()"></button>
          </div>
          <div class="modal-body">{{ message() }}</div>
          <div class="modal-footer">
            <button type="button" class="btn btn-light" (click)="cancelled.emit()">Cancel</button>
            <button type="button" class="btn btn-danger" [disabled]="busy()" (click)="confirmed.emit()">
              @if (busy()) {
                <span class="spinner-border spinner-border-sm me-1" aria-hidden="true"></span>
              }
              {{ confirmText() }}
            </button>
          </div>
        </div>
      </div>
    </div>
  `,
})
export class ConfirmDialog {
  readonly title = input.required<string>();
  readonly message = input.required<string>();
  readonly confirmText = input('Delete');
  readonly busy = input(false);

  readonly confirmed = output();
  readonly cancelled = output();
}

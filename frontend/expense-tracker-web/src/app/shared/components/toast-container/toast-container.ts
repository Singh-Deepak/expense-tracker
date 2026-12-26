import { Component, inject } from '@angular/core';
import { ToastService } from '../../../core/services/toast.service';

// Shows short messages in the bottom-right corner. Screen readers announce them through the live region.
@Component({
  selector: 'app-toast-container',
  template: `
    <div class="toast-container position-fixed bottom-0 end-0 p-3" style="z-index: 2100" aria-live="polite" aria-atomic="false">
      @for (toast of toasts.toasts(); track toast.id) {
        <div class="toast show align-items-center border-0 mb-2" [class]="'text-bg-' + toast.type" role="status">
          <div class="d-flex">
            <div class="toast-body">{{ toast.message }}</div>
            <button type="button" class="btn-close btn-close-white me-2 m-auto" aria-label="Dismiss message" (click)="toasts.dismiss(toast.id)"></button>
          </div>
        </div>
      }
    </div>
  `,
})
export class ToastContainer {
  protected readonly toasts = inject(ToastService);
}

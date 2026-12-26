import { Component, input, output } from '@angular/core';

@Component({
  selector: 'app-error-alert',
  template: `
    <div class="alert alert-danger d-flex flex-wrap align-items-center justify-content-between gap-2" role="alert">
      <span>{{ message() }}</span>
      @if (retryable()) {
        <button type="button" class="btn btn-sm btn-outline-danger" (click)="retry.emit()">Try again</button>
      }
    </div>
  `,
})
export class ErrorAlert {
  readonly message = input.required<string>();
  readonly retryable = input(true);
  readonly retry = output();
}

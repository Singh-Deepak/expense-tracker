import { HttpErrorResponse } from '@angular/common/http';
import { ErrorHandler, inject, Injectable } from '@angular/core';
import { getErrorMessage } from '../models/api-error';
import { ToastService } from '../services/toast.service';

// Last line of defence: anything not handled by a component ends up here instead of failing silently.
@Injectable()
export class GlobalErrorHandler implements ErrorHandler {
  private readonly toasts = inject(ToastService);

  handleError(error: unknown): void {
    console.error(error);

    this.toasts.error(
      error instanceof HttpErrorResponse ? getErrorMessage(error) : 'Something unexpected went wrong. Please try again.',
    );
  }
}

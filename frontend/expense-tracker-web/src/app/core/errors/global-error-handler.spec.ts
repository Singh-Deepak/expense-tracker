import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { ToastService } from '../services/toast.service';
import { GlobalErrorHandler } from './global-error-handler';

describe('GlobalErrorHandler', () => {
  let handler: GlobalErrorHandler;
  let toasts: ToastService;

  beforeEach(() => {
    vi.spyOn(console, 'error').mockImplementation(() => undefined);
    TestBed.configureTestingModule({ providers: [GlobalErrorHandler] });
    handler = TestBed.inject(GlobalErrorHandler);
    toasts = TestBed.inject(ToastService);
  });

  afterEach(() => vi.restoreAllMocks());

  it('logs the error and shows a generic toast for unexpected exceptions', () => {
    handler.handleError(new TypeError('boom'));

    expect(console.error).toHaveBeenCalled();
    expect(toasts.toasts()[0]).toMatchObject({ type: 'danger', message: 'Something unexpected went wrong. Please try again.' });
  });

  it('shows the friendly HTTP message for an HTTP error nobody handled', () => {
    handler.handleError(new HttpErrorResponse({ status: 0 }));

    expect(toasts.toasts()[0].message).toContain('Cannot reach the server');
  });
});

import { HttpErrorResponse } from '@angular/common/http';

// Shape of the RFC 7807 ProblemDetails responses produced by the API's global exception handler.
export interface ApiProblem {
  title?: string;
  detail?: string;
  status?: number;
  errors?: Record<string, string[]>;
}

// Turns any failed request into one short, friendly sentence for the user.
export function getErrorMessage(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 0) {
      return 'Cannot reach the server. Please check your connection and try again.';
    }
    if (error.status >= 500) {
      return 'The server ran into a problem. Please try again in a moment.';
    }

    const problem = error.error as ApiProblem | null;
    if (problem?.detail) {
      return problem.detail;
    }
    if (problem?.errors) {
      return Object.values(problem.errors).flat()[0] ?? 'Validation failed.';
    }
    if (error.status === 403) {
      return 'You do not have permission to do that.';
    }
    if (error.status === 404) {
      return 'We could not find what you were looking for.';
    }
    if (error.status === 429) {
      return 'Too many requests. Please wait a moment and try again.';
    }
  }
  return 'Something went wrong. Please try again.';
}

export function getFieldErrors(error: unknown): Record<string, string[]> {
  return error instanceof HttpErrorResponse ? ((error.error as ApiProblem | null)?.errors ?? {}) : {};
}

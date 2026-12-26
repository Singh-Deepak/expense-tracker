import { HttpErrorResponse } from '@angular/common/http';
import { getErrorMessage, getFieldErrors } from './api-error';

const http = (status: number, error: unknown = null) => new HttpErrorResponse({ status, error });

describe('getErrorMessage', () => {
  it('explains a network failure', () => {
    expect(getErrorMessage(http(0))).toContain('Cannot reach the server');
  });

  it('hides technical details of server errors', () => {
    expect(getErrorMessage(http(500, { detail: 'NullReferenceException at ...' }))).toBe(
      'The server ran into a problem. Please try again in a moment.',
    );
    expect(getErrorMessage(http(503))).toContain('server ran into a problem');
  });

  it('shows the API detail for client errors', () => {
    expect(getErrorMessage(http(409, { detail: 'An account with this email already exists.' }))).toBe(
      'An account with this email already exists.',
    );
  });

  it('falls back to the first validation message', () => {
    expect(getErrorMessage(http(400, { errors: { email: ['Enter a valid email.'], password: ['Too short.'] } }))).toBe('Enter a valid email.');
  });

  it('has sensible defaults for 403, 404 and 429 without a body', () => {
    expect(getErrorMessage(http(403))).toContain('permission');
    expect(getErrorMessage(http(404))).toContain('could not find');
    expect(getErrorMessage(http(429))).toContain('Too many requests');
  });

  it('handles values that are not HTTP errors', () => {
    expect(getErrorMessage(new Error('x'))).toBe('Something went wrong. Please try again.');
  });
});

describe('getFieldErrors', () => {
  it('returns the errors dictionary of a validation response', () => {
    expect(getFieldErrors(http(400, { errors: { title: ['Required'] } }))).toEqual({ title: ['Required'] });
  });

  it('returns an empty object otherwise', () => {
    expect(getFieldErrors(http(500))).toEqual({});
    expect(getFieldErrors('nope')).toEqual({});
  });
});

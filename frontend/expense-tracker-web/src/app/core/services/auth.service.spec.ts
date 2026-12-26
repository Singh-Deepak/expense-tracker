import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { environment } from '../../../environments/environment';
import { AuthResponse } from '../models/auth.models';
import { AuthService } from './auth.service';
import { CategoryService } from './category.service';

const STORAGE_KEY = 'expense_tracker_session';

function fakeResponse(expiresInMs: number): AuthResponse {
  return {
    token: 'jwt-token',
    expiresAtUtc: new Date(Date.now() + expiresInMs).toISOString(),
    user: { id: '1', fullName: 'Jane Doe', email: 'jane@example.com', createdAt: new Date().toISOString() },
  };
}

describe('AuthService', () => {
  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    });
  });

  afterEach(() => localStorage.clear());

  it('stores the session after a successful login', () => {
    const auth = TestBed.inject(AuthService);
    const http = TestBed.inject(HttpTestingController);

    auth.login({ email: 'jane@example.com', password: 'Passw0rdOk' }).subscribe();
    http.expectOne(`${environment.apiUrl}/auth/login`).flush(fakeResponse(60_000));

    expect(auth.isLoggedIn()).toBe(true);
    expect(auth.token()).toBe('jwt-token');
    expect(auth.user()?.email).toBe('jane@example.com');
    expect(localStorage.getItem(STORAGE_KEY)).not.toBeNull();
  });

  it('clears the cached categories on login and on logout, so users never see each other\'s', () => {
    const auth = TestBed.inject(AuthService);
    const categories = TestBed.inject(CategoryService);
    const http = TestBed.inject(HttpTestingController);
    vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const reset = vi.spyOn(categories, 'reset');

    auth.login({ email: 'a@b.c', password: 'x' }).subscribe();
    http.expectOne(`${environment.apiUrl}/auth/login`).flush(fakeResponse(60_000));
    expect(reset).toHaveBeenCalledTimes(1);

    categories.ensureLoaded();
    http.expectOne(`${environment.apiUrl}/categories`).flush([{ id: 1, name: 'Food', sortOrder: 0, expenseCount: 0 }]);
    expect(categories.categories().length).toBe(1);

    auth.logout();

    expect(reset).toHaveBeenCalledTimes(2);
    expect(categories.categories()).toEqual([]);
    expect(categories.status()).toBe('idle');
  });

  it('clears the session and goes to the login page on logout', () => {
    const auth = TestBed.inject(AuthService);
    const router = TestBed.inject(Router);
    const navigate = vi.spyOn(router, 'navigate').mockResolvedValue(true);
    const http = TestBed.inject(HttpTestingController);
    auth.login({ email: 'a@b.c', password: 'x' }).subscribe();
    http.expectOne(`${environment.apiUrl}/auth/login`).flush(fakeResponse(60_000));

    auth.logout();

    expect(auth.isLoggedIn()).toBe(false);
    expect(localStorage.getItem(STORAGE_KEY)).toBeNull();
    expect(navigate).toHaveBeenCalledWith(['/login'], { queryParams: undefined });
  });

  it('restores a still-valid session from storage', () => {
    const response = fakeResponse(60_000);
    localStorage.setItem(STORAGE_KEY, JSON.stringify(response));

    const auth = TestBed.inject(AuthService);

    expect(auth.hasValidSession()).toBe(true);
    expect(auth.user()?.fullName).toBe('Jane Doe');
  });

  it('ignores and removes an expired stored session', () => {
    localStorage.setItem(STORAGE_KEY, JSON.stringify(fakeResponse(-1_000)));

    const auth = TestBed.inject(AuthService);

    expect(auth.isLoggedIn()).toBe(false);
    expect(localStorage.getItem(STORAGE_KEY)).toBeNull();
  });

  // Anything in localStorage can be corrupted or edited by hand: the app must not trust its shape.
  it.each([
    ['not JSON at all', 'this is {not json'],
    ['a JSON string', JSON.stringify('hello')],
    ['null', 'null'],
    ['an empty object', '{}'],
    ['a missing token', JSON.stringify({ ...fakeResponse(60_000), token: '' })],
    ['a non-string token', JSON.stringify({ ...fakeResponse(60_000), token: 12345 })],
    ['an unparseable expiry', JSON.stringify({ ...fakeResponse(60_000), expiresAtUtc: 'tomorrow-ish' })],
    ['a missing user', JSON.stringify({ token: 't', expiresAtUtc: new Date(Date.now() + 60_000).toISOString() })],
    ['a user without an email', JSON.stringify({ ...fakeResponse(60_000), user: { id: '1', fullName: 'Jane' } })],
    ['a user that is not an object', JSON.stringify({ ...fakeResponse(60_000), user: 'jane' })],
  ])('discards a stored session that is %s', (_label, stored) => {
    localStorage.setItem(STORAGE_KEY, stored);

    const auth = TestBed.inject(AuthService);

    expect(auth.isLoggedIn()).toBe(false);
    expect(auth.token()).toBeNull();
    expect(localStorage.getItem(STORAGE_KEY)).toBeNull();
  });

  it('rejects an expired session at navigation time even if the timer has not fired yet', () => {
    const auth = TestBed.inject(AuthService);
    const http = TestBed.inject(HttpTestingController);
    auth.login({ email: 'a@b.c', password: 'x' }).subscribe();
    http.expectOne(`${environment.apiUrl}/auth/login`).flush(fakeResponse(60_000));

    vi.spyOn(Date, 'now').mockReturnValue(Date.now() + 120_000);

    expect(auth.hasValidSession()).toBe(false);
    expect(auth.isLoggedIn()).toBe(false);
    vi.restoreAllMocks();
  });

  it('ends the session automatically when the token expires', () => {
    vi.useFakeTimers();
    try {
      const auth = TestBed.inject(AuthService);
      const router = TestBed.inject(Router);
      vi.spyOn(router, 'navigate').mockResolvedValue(true);
      const http = TestBed.inject(HttpTestingController);
      auth.login({ email: 'a@b.c', password: 'x' }).subscribe();
      http.expectOne(`${environment.apiUrl}/auth/login`).flush(fakeResponse(5_000));

      vi.advanceTimersByTime(5_001);

      expect(auth.isLoggedIn()).toBe(false);
    } finally {
      vi.useRealTimers();
    }
  });
});

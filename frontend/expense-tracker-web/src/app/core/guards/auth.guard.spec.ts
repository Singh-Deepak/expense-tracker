import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, provideRouter, Router, RouterStateSnapshot, UrlTree } from '@angular/router';
import { AuthService } from '../services/auth.service';
import { authGuard, guestGuard } from './auth.guard';

describe('route guards', () => {
  const auth = { hasValidSession: vi.fn() };
  const route = {} as ActivatedRouteSnapshot;
  const state = { url: '/dashboard' } as RouterStateSnapshot;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: AuthService, useValue: auth }],
    });
  });

  it('authGuard allows a logged-in user', () => {
    auth.hasValidSession.mockReturnValue(true);

    expect(TestBed.runInInjectionContext(() => authGuard(route, state))).toBe(true);
  });

  it('authGuard redirects to login and remembers the target URL', () => {
    auth.hasValidSession.mockReturnValue(false);

    const result = TestBed.runInInjectionContext(() => authGuard(route, state)) as UrlTree;

    expect(TestBed.inject(Router).serializeUrl(result)).toBe('/login?returnUrl=%2Fdashboard');
  });

  it('guestGuard sends a logged-in user to the dashboard', () => {
    auth.hasValidSession.mockReturnValue(true);

    const result = TestBed.runInInjectionContext(() => guestGuard(route, state)) as UrlTree;

    expect(TestBed.inject(Router).serializeUrl(result)).toBe('/dashboard');
  });

  it('guestGuard allows an anonymous visitor', () => {
    auth.hasValidSession.mockReturnValue(false);

    expect(TestBed.runInInjectionContext(() => guestGuard(route, state))).toBe(true);
  });
});

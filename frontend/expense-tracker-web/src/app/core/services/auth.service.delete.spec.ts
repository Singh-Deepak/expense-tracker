import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { environment } from '../../../environments/environment';
import { AuthService } from './auth.service';

const STORAGE_KEY = 'expense_tracker_session';

describe('AuthService.deleteAccount', () => {
  let auth: AuthService;
  let http: HttpTestingController;
  let navigate: ReturnType<typeof vi.spyOn>;

  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()] });
    auth = TestBed.inject(AuthService);
    http = TestBed.inject(HttpTestingController);
    navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    auth.login({ email: 'a@b.c', password: 'x' }).subscribe();
    http.expectOne(`${environment.apiUrl}/auth/login`).flush({
      token: 'jwt',
      expiresAtUtc: new Date(Date.now() + 60_000).toISOString(),
      user: { id: '1', fullName: 'Jane', email: 'a@b.c', createdAt: new Date().toISOString() },
    });
  });

  afterEach(() => localStorage.clear());

  it('calls DELETE /auth/me, then signs out and shows the login page with a confirmation flag', () => {
    auth.deleteAccount().subscribe();

    const req = http.expectOne(`${environment.apiUrl}/auth/me`);
    expect(req.request.method).toBe('DELETE');
    req.flush(null, { status: 204, statusText: 'No Content' });

    expect(auth.isLoggedIn()).toBe(false);
    expect(localStorage.getItem(STORAGE_KEY)).toBeNull();
    expect(navigate).toHaveBeenCalledWith(['/login'], { queryParams: { accountDeleted: true } });
  });

  it('stays signed in when the server refuses', () => {
    let failed = false;
    auth.deleteAccount().subscribe({ error: () => (failed = true) });

    http.expectOne(`${environment.apiUrl}/auth/me`).flush({ title: 'x' }, { status: 500, statusText: 'Server Error' });

    expect(failed).toBe(true);
    expect(auth.isLoggedIn()).toBe(true);
    expect(navigate).not.toHaveBeenCalled();
  });
});

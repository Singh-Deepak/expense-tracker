import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { environment } from '../../../environments/environment';
import { AuthService } from '../services/auth.service';
import { authInterceptor } from './auth.interceptor';
import { unauthorizedInterceptor } from './unauthorized.interceptor';

describe('HTTP interceptors', () => {
  let http: HttpClient;
  let controller: HttpTestingController;
  const auth = { token: vi.fn(), logout: vi.fn() };

  beforeEach(() => {
    auth.token.mockReset();
    auth.logout.mockReset();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([authInterceptor, unauthorizedInterceptor])),
        provideHttpClientTesting(),
        { provide: AuthService, useValue: auth },
      ],
    });
    http = TestBed.inject(HttpClient);
    controller = TestBed.inject(HttpTestingController);
  });

  it('adds the bearer token to API requests', () => {
    auth.token.mockReturnValue('jwt-token');

    http.get(`${environment.apiUrl}/expenses`).subscribe();

    const req = controller.expectOne(`${environment.apiUrl}/expenses`);
    expect(req.request.headers.get('Authorization')).toBe('Bearer jwt-token');
    req.flush({});
  });

  it('does not send the token to other hosts', () => {
    auth.token.mockReturnValue('jwt-token');

    http.get('https://example.org/data').subscribe();

    const req = controller.expectOne('https://example.org/data');
    expect(req.request.headers.has('Authorization')).toBe(false);
    req.flush({});
  });

  it('logs out when a protected call returns 401', () => {
    http.get(`${environment.apiUrl}/expenses`).subscribe({ error: () => undefined });

    controller.expectOne(`${environment.apiUrl}/expenses`).flush({}, { status: 401, statusText: 'Unauthorized' });

    expect(auth.logout).toHaveBeenCalledWith({ sessionExpired: true });
  });

  it('does not log out when the login call itself returns 401', () => {
    http.post(`${environment.apiUrl}/auth/login`, {}).subscribe({ error: () => undefined });

    controller.expectOne(`${environment.apiUrl}/auth/login`).flush({}, { status: 401, statusText: 'Unauthorized' });

    expect(auth.logout).not.toHaveBeenCalled();
  });
});

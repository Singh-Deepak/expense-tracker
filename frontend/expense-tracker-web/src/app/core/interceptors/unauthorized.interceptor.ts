import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, throwError } from 'rxjs';
import { AuthService } from '../services/auth.service';

const PUBLIC_AUTH_URLS = ['/auth/login', '/auth/register'];

// A 401 from a protected call means the token expired or was rejected: end the session and go to login.
export const unauthorizedInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(AuthService);

  return next(req).pipe(
    catchError((error: unknown) => {
      const isPublicCall = PUBLIC_AUTH_URLS.some((url) => req.url.endsWith(url));
      if (error instanceof HttpErrorResponse && error.status === 401 && !isPublicCall) {
        auth.logout({ sessionExpired: true });
      }
      return throwError(() => error);
    }),
  );
};

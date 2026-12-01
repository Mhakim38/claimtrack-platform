import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { SessionService } from './session.service';

/**
 * Adds the development identity header to every API call.
 * A 401 means the stored user is gone or unknown, so sign out and go back to the picker.
 */
export const userIdInterceptor: HttpInterceptorFn = (req, next) => {
  const session = inject(SessionService);
  const router = inject(Router);
  const user = session.user();

  const request = user && req.url.startsWith('/api/')
    ? req.clone({ setHeaders: { 'X-User-Id': user.id } })
    : req;

  return next(request).pipe(
    catchError((err: unknown) => {
      if (err instanceof HttpErrorResponse && err.status === 401) {
        session.signOut();
        router.navigate(['/sign-in']);
      }
      return throwError(() => err);
    }),
  );
};

import { HttpErrorResponse, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, from, switchMap, throwError } from 'rxjs';
import { environment } from '../../../environments/environment';
import { AuthService } from '../auth/auth.service';

export const authInterceptor: HttpInterceptorFn = (req, next) => {
  if (!req.url.startsWith(environment.apiBaseUrl)) return next(req);

  const auth = inject(AuthService);
  const isAuthCall = req.url.startsWith(`${environment.apiBaseUrl}/auth/`);

  // Adds the token and lets the browser send the refresh cookie.
  const prepare = (r: HttpRequest<unknown>) => {
    const token = auth.accessToken;
    return r.clone({
      withCredentials: true,
      setHeaders: token ? { Authorization: `Bearer ${token}` } : {},
    });
  };

  return next(prepare(req)).pipe(
    catchError((err: HttpErrorResponse) => {
      if (err.status !== 401 || isAuthCall) return throwError(() => err);

      // Token expired: renew once, then repeat the request.
      return from(auth.refresh()).pipe(
        switchMap((ok) => {
          if (ok) return next(prepare(req));
          auth.sessionExpired();
          return throwError(() => err);
        }),
      );
    }),
  );
};
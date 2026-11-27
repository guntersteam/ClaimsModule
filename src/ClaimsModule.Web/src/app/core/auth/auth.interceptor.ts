import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, throwError } from 'rxjs';
import { API_BASE_URL } from '../api/api-config';
import { ApiError } from '../api/api-error';
import { NotificationService } from '../http/notification.service';
import { SessionStore } from './session.store';

/**
 * [T] §3.7.4: adds the Bearer token to every API call (and only to API calls). A 401 from the API means the token is
 * missing, invalid or expired: the session ends and the user is sent to the sign-in page.
 */
export const authInterceptor: HttpInterceptorFn = (request, next) => {
  const session = inject(SessionStore);
  const notifications = inject(NotificationService);
  const apiBaseUrl = inject(API_BASE_URL);

  const token = session.token();
  const isApiCall = request.url.startsWith(apiBaseUrl);
  const isLogin = request.url.startsWith(`${apiBaseUrl}/auth/`);
  const authorised = token && isApiCall && !isLogin ? request.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : request;

  return next(authorised).pipe(
    catchError((error: unknown) => {
      if (isApiCall && !isLogin && ApiError.from(error).status === 401 && session.isAuthenticated()) {
        notifications.info('Your session has expired. Please sign in again.');
        session.logout('expired');
      }
      return throwError(() => error);
    }),
  );
};

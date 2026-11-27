import { HttpContextToken, HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, throwError } from 'rxjs';
import { ApiError } from '../api/api-error';
import { NotificationService, NotificationSeverity } from './notification.service';

/** Set on a request whose failure the caller reports itself (used only by the login page's own error panel). */
export const SUPPRESS_ERROR_NOTIFICATION = new HttpContextToken<boolean>(() => false);

/**
 * [S] §11.4: every API error is caught at the service layer and shown as a snackbar with an appropriate severity.
 * Callers receive a typed ApiError so forms can also show field errors inline. 401 is handled by the auth interceptor.
 */
export const errorInterceptor: HttpInterceptorFn = (request, next) => {
  const notifications = inject(NotificationService);

  return next(request).pipe(
    catchError((error: unknown) => {
      const apiError = ApiError.from(error);
      if (error instanceof HttpErrorResponse && apiError.status !== 401 && !request.context.get(SUPPRESS_ERROR_NOTIFICATION)) {
        notifications.show(apiError.message, severityOf(apiError.status));
      }
      return throwError(() => apiError);
    }),
  );
};

export function severityOf(status: number): NotificationSeverity {
  if (status === 0 || status === 403 || status >= 500) {
    return 'error';
  }
  return 'warning';
}

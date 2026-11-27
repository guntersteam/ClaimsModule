import { inject, Injectable } from '@angular/core';
import { MatSnackBar } from '@angular/material/snack-bar';

export type NotificationSeverity = 'success' | 'info' | 'warning' | 'error';

/** Snackbar notifications with a severity ([S] §11.4). */
@Injectable({ providedIn: 'root' })
export class NotificationService {
  private readonly snackBar = inject(MatSnackBar);

  success(message: string): void {
    this.show(message, 'success');
  }

  info(message: string): void {
    this.show(message, 'info');
  }

  warning(message: string): void {
    this.show(message, 'warning');
  }

  error(message: string): void {
    this.show(message, 'error');
  }

  show(message: string, severity: NotificationSeverity): void {
    this.snackBar.open(message, 'Dismiss', {
      panelClass: `snack-${severity}`,
      duration: severity === 'error' ? 10_000 : 5_000,
      politeness: severity === 'error' ? 'assertive' : 'polite',
    });
  }
}

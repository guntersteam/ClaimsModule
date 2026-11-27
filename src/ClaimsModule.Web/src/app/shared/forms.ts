import { AbstractControl, ValidationErrors, ValidatorFn } from '@angular/forms';
import { ApiError } from '../core/api/api-error';

/**
 * Puts a 422's field errors onto the matching controls as `{ server: message }` (shown by `mat-error`). Keys are the
 * API's property paths (e.g. `LossDate`, `Parties[0].Email`), matched case-insensitively. Returns the messages that
 * matched no control, for a form-level summary.
 */
export function applyServerErrors(error: ApiError, controls: Record<string, AbstractControl | null | undefined>): string[] {
  const byKey = new Map(Object.entries(controls).map(([key, control]) => [key.toLowerCase(), control]));
  const unmatched: string[] = [];
  for (const [key, messages] of Object.entries(error.fieldErrors)) {
    const control = byKey.get(key.toLowerCase());
    if (control) {
      control.setErrors({ ...(control.errors ?? {}), server: messages[0] });
      control.markAsTouched();
    } else {
      unmatched.push(...messages);
    }
  }
  if (!Object.keys(error.fieldErrors).length && error.status === 422) {
    unmatched.push(error.message);
  }
  return unmatched;
}

/** Rejects values with no visible characters (spaces only). */
export const notBlank: ValidatorFn = (control: AbstractControl): ValidationErrors | null =>
  typeof control.value === 'string' && control.value.length > 0 && control.value.trim().length === 0 ? { blank: true } : null;

/** Minimum length counted on the trimmed value ([S] BR-C-05 / §11.2: 20 characters). */
export function minTrimmedLength(min: number): ValidatorFn {
  return (control: AbstractControl): ValidationErrors | null => {
    const value = typeof control.value === 'string' ? control.value.trim() : '';
    return value.length > 0 && value.length < min ? { minTrimmedLength: { requiredLength: min, actualLength: value.length } } : null;
  };
}

/** Local calendar date as yyyy-MM-dd (policy periods are DateOnly values, Q-22). */
export function toDateOnly(date: Date): string {
  const month = String(date.getMonth() + 1).padStart(2, '0');
  const day = String(date.getDate()).padStart(2, '0');
  return `${date.getFullYear()}-${month}-${day}`;
}

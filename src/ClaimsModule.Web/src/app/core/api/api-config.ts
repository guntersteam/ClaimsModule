import { InjectionToken } from '@angular/core';
import { environment } from '../../../environments/environment';

/** Base URL of the Claims API (no trailing slash). Overridable in tests and per deployment environment. */
export const API_BASE_URL = new InjectionToken<string>('API_BASE_URL', {
  providedIn: 'root',
  factory: () => environment.apiBaseUrl.replace(/\/+$/, ''),
});

export const IDEMPOTENCY_KEY_HEADER = 'Idempotency-Key';

/** One key per logical submission; callers reuse it when retrying the same submission (decision P3-3). */
export function newIdempotencyKey(): string {
  return crypto.randomUUID();
}

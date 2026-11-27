import { HttpErrorResponse } from '@angular/common/http';
import { ClaimStatus } from './api.models';

/** The API's error body ([S] §10.4 plus the Phase 3 extensions `ruleCodes` and `validNextStatuses`). */
export interface ApiProblem {
  type?: string;
  title?: string;
  status?: number;
  errors?: Record<string, string[]>;
  ruleCodes?: string[];
  validNextStatuses?: ClaimStatus[];
  traceId?: string;
}

/** Every failed API call surfaces as an ApiError (see errorInterceptor). */
export class ApiError extends Error {
  constructor(
    readonly status: number,
    readonly problem: ApiProblem | null,
    message: string,
  ) {
    super(message);
    this.name = 'ApiError';
  }

  static from(error: unknown): ApiError {
    if (error instanceof ApiError) {
      return error;
    }

    if (error instanceof HttpErrorResponse) {
      const problem = isProblem(error.error) ? error.error : null;
      return new ApiError(error.status, problem, describe(error.status, problem));
    }

    return new ApiError(0, null, error instanceof Error ? error.message : 'Unexpected error.');
  }

  get isNetworkError(): boolean {
    return this.status === 0;
  }

  get ruleCodes(): string[] {
    return this.problem?.ruleCodes ?? [];
  }

  /** Field → messages, as returned by the API (keys are PascalCase property paths, e.g. `Parties[0].Email`). */
  get fieldErrors(): Record<string, string[]> {
    return this.problem?.errors ?? {};
  }

  /** All messages, flattened, for summaries. */
  get messages(): string[] {
    return Object.values(this.fieldErrors).flat();
  }
}

function isProblem(body: unknown): body is ApiProblem {
  return typeof body === 'object' && body !== null && ('title' in body || 'errors' in body || 'type' in body);
}

function describe(status: number, problem: ApiProblem | null): string {
  const firstMessage = problem?.errors ? Object.values(problem.errors).flat()[0] : undefined;
  switch (status) {
    case 0:
      return 'The server could not be reached. Check your connection and try again.';
    case 401:
      return 'Your session has expired. Please sign in again.';
    case 403:
      return firstMessage ?? problem?.title ?? 'You do not have permission to perform this action.';
    case 404:
      return problem?.title ?? 'The requested record was not found.';
    case 409:
      return problem?.title ?? 'The record was changed by someone else. Reload and try again.';
    case 400:
    case 422:
      return firstMessage ?? problem?.title ?? 'The request is invalid.';
    default:
      return status >= 500
        ? `Something went wrong on the server${problem?.traceId ? ` (reference ${problem.traceId})` : ''}.`
        : (problem?.title ?? `Request failed (${status}).`);
  }
}

import { HttpErrorResponse } from '@angular/common/http';
import { Problem } from './api.models';

/** Turns any HTTP failure into problem details, so screens handle one shape. */
export function toProblem(err: unknown): Problem {
  if (err instanceof HttpErrorResponse) {
    const body = err.error;
    if (body && typeof body === 'object' && 'title' in body) {
      return { ...(body as Problem), status: err.status };
    }
    if (err.status === 0) {
      return { title: 'Could not reach the server.', detail: 'Check that the API is running.', status: 0 };
    }
    return { title: 'Something went wrong.', status: err.status };
  }
  return { title: 'Something went wrong.', status: 0 };
}

/** First message for one field from a 422 errors map (field names may be camelCase or PascalCase). */
export function fieldError(problem: Problem | null, field: string): string | null {
  if (!problem?.errors) return null;
  const key = Object.keys(problem.errors).find((k) => k.toLowerCase() === field.toLowerCase());
  return key ? problem.errors[key][0] ?? null : null;
}

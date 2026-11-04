import { HttpErrorResponse } from '@angular/common/http';

/** Turns an API error into one message the user can read. */
export function messageFrom(err: unknown): string {
  const e = err as HttpErrorResponse;
  if (e?.status === 0) return 'Cannot reach the server. Check your connection.';
  if (e?.status === 429) return 'Too many attempts. Please wait a minute and try again.';

  const body = e?.error;
  if (body?.errors) {
    const first = Object.values(body.errors as Record<string, string[]>)[0];
    if (first?.length) return first[0];
  }
  if (typeof body?.detail === 'string') return body.detail;
  if (e?.status === 403) return 'You do not have permission to do this.';
  return 'Something went wrong. Please try again.';
}
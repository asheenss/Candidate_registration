import { HttpErrorResponse } from '@angular/common/http';

/** A message that can be shown to the user. */
export function errorMessage(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 0) {
      return 'The server cannot be reached. Check your connection and try again.';
    }
    if (typeof error.error?.title === 'string' && error.status !== 404) {
      return error.error.title;
    }
  }
  return 'Something went wrong. Please try again.';
}

/** Resources wrap errors that are not Error instances, and keep the original as the cause. */
export function originalError(error: Error | undefined): unknown {
  return error instanceof HttpErrorResponse ? error : (error?.cause ?? error);
}

/** Messages from the API about invalid or already registered values, keyed by form control name. */
export function fieldErrors(error: unknown): Record<string, string> {
  const errors: Record<string, string[]> =
    error instanceof HttpErrorResponse && (error.status === 400 || error.status === 409)
      ? (error.error?.errors ?? {})
      : {};
  return Object.fromEntries(
    Object.entries(errors).map(([field, messages]) => [
      field.charAt(0).toLowerCase() + field.slice(1),
      messages.join(' '),
    ]),
  );
}

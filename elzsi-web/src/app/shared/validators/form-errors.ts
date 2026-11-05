import { AbstractControl, FormGroup } from '@angular/forms';

/** One readable message for a control, or null if it is fine or untouched. */
export function errorText(
  control: AbstractControl | null,
  label: string,
  overrides: Record<string, string> = {},
): string | null {
  if (!control || !control.errors || !(control.touched || control.dirty)) return null;
  const e = control.errors;

  if (e['server']) return String(e['server']);
  for (const key of Object.keys(e)) if (overrides[key]) return overrides[key];

  if (e['required']) return `${label} is required.`;
  if (e['maxlength']) return `${label} is too long (max ${e['maxlength'].requiredLength}).`;
  if (e['pattern']) return `${label} format is not valid.`;
  if (e['maxDecimals']) return `${label} can have at most ${e['maxDecimals'].max} decimal places.`;
  if (e['min']) return `${label} must be at least ${e['min'].min}.`;
  if (e['max']) return `${label} is too large.`;
  return `${label} is not valid.`;
}

/**
 * Puts the API's validation errors onto the matching fields.
 * Returns the messages that did not match any field, so the page can show them in a banner.
 */
export function applyServerErrors(form: FormGroup, errors: Record<string, string[]>): string[] {
  const unmatched: string[] = [];
  for (const [key, messages] of Object.entries(errors)) {
    const name = key.charAt(0).toLowerCase() + key.slice(1);
    const control = form.get(name);
    if (control && messages.length) {
      control.setErrors({ server: messages[0] });
      control.markAsTouched();
    } else if (messages.length) {
      unmatched.push(messages[0]);
    }
  }
  return unmatched;
}
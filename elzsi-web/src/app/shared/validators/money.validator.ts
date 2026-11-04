import { ValidatorFn } from '@angular/forms';

/** Allows at most n decimal places (money = 2). */
export function maxDecimals(n: number): ValidatorFn {
  return (control) => {
    const v = control.value;
    if (v === null || v === undefined || v === '') return null;
    const m = /^-?\d+(?:\.(\d+))?$/.exec(String(v));
    if (!m) return { maxDecimals: { max: n } };
    return m[1] && m[1].length > n ? { maxDecimals: { max: n } } : null;
  };
}
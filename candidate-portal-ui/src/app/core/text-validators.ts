import { ValidatorFn } from '@angular/forms';

/** Checks for text and numbers. The API applies the same rules: keep in step with CandidateValidator.cs. */

/** Letters of any alphabet, with the marks, joiners and punctuation that names contain. */
const NAME = /^\p{L}[\p{L}\p{M}\u200C\u200D'’. -]*$/u;

export const isName = (value: string) => NAME.test(value.trim());

/** Tells real words from entries such as "12345" or "---". */
export const hasLetters = (minimum: number) => (value: string) =>
  (value.match(/\p{L}/gu)?.length ?? 0) >= minimum;

export const atMostTwoDecimals: ValidatorFn = ({ value }) =>
  value !== null && /\.\d{3}|e-/.test(String(value)) ? { decimals: true } : null;

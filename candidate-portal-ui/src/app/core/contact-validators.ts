import { ValidatorFn } from '@angular/forms';

/** Contact detail checks. The API applies the same rules: keep in step with CandidateValidator.cs. */

const EMAIL =
  /^(?!\.)(?!.*\.\.)[^\s@,;:<>()[\]\\"]{1,64}(?<!\.)@(?:[A-Za-z0-9](?:[A-Za-z0-9-]*[A-Za-z0-9])?\.)+[A-Za-z]{2,}$/;

/** A UAE mobile number, with or without the country code or the leading 0. */
const MOBILE = /^(?:(?:\+|00)?971|0)?(5\d)(\d{3})(\d{4})$/;

const PROFILES = {
  linkedin: { host: 'linkedin.com', path: /^\/in\/[^/]{3,300}(?:\/.*)?$/ },
  github: { host: 'github.com', path: /^\/[A-Za-z0-9](?:-?[A-Za-z0-9]){0,38}\/?$/ },
};

export const isEmail = (value: string) => EMAIL.test(value.trim());

const mobileParts = (value: string) => MOBILE.exec(value.replace(/[\s()-]/g, ''))?.slice(1) ?? null;

/** Digits allowed after the country code: 9, or 10 with the leading 0. */
export const MAXIMUM_MOBILE_DIGITS = 10;

export const hasTooManyMobileDigits = (value: string) =>
  value.replace(/\D/g, '').replace(/^(?:00)?971/, '').length > MAXIMUM_MOBILE_DIGITS;

export const isMobileNumber = (value: string) => mobileParts(value) !== null;

/** The part after +971, spaced for reading: "50 123 4567". Anything else is returned unchanged. */
export const localMobileNumber = (value: string) => mobileParts(value)?.join(' ') ?? value;

/** The number as it is saved: "+971501234567". Anything else is returned unchanged. */
export function fullMobileNumber(value: string): string {
  const parts = mobileParts(value);
  return parts ? `+971${parts.join('')}` : value;
}

/** Adds https:// when the address was typed without it, as in "linkedin.com/in/name". */
export function withScheme(value: string): string {
  const address = value.trim();
  return !address || /^https?:\/\//i.test(address) ? address : `https://${address}`;
}

export function isProfile(site: keyof typeof PROFILES, value: string): boolean {
  const { host, path } = PROFILES[site];
  try {
    const url = new URL(withScheme(value));
    return (url.hostname === host || url.hostname.endsWith(`.${host}`)) && path.test(url.pathname);
  } catch {
    return false;
  }
}

/** Reports a "format" error. Blank values pass, so combine with Validators.required where needed. */
export const format =
  (isValid: (value: string) => boolean): ValidatorFn =>
  ({ value }) =>
    !value.trim() || isValid(value) ? null : { format: true };

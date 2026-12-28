import { Injectable } from '@angular/core';
import { NativeDateAdapter } from '@angular/material/core';

/** Formats the local calendar date as yyyy-MM-dd. (toISOString would shift it to UTC.) */
export function toIsoDate(date: Date): string {
  const pad = (value: number, length: number) => String(value).padStart(length, '0');
  return `${pad(date.getFullYear(), 4)}-${pad(date.getMonth() + 1, 2)}-${pad(date.getDate(), 2)}`;
}

/**
 * Reads typed dates as day/month/year. The built-in adapter always assumes month/day/year.
 * The slashes can be left out of a full date, because some phone number pads have no "/" key.
 */
@Injectable()
export class DayFirstDateAdapter extends NativeDateAdapter {
  override parse(value: unknown): Date | null {
    if (typeof value !== 'string' || !value.trim()) {
      return null;
    }
    const match = /^(?:(\d{1,2})\/(\d{1,2})\/|(\d{2})(\d{2}))(\d{4})$/.exec(value.trim());
    if (!match) {
      return this.invalid();
    }
    const [day, month, year] = match.slice(1).filter(Boolean).map(Number);
    const date = new Date(year, month - 1, day);
    return date.getMonth() === month - 1 && date.getDate() === day ? date : this.invalid();
  }
}

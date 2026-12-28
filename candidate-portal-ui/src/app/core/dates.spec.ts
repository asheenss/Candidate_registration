import { TestBed } from '@angular/core/testing';
import { DayFirstDateAdapter, toIsoDate } from './dates';

describe('Dates', () => {
  it('formats the local date, whatever the time zone', () => {
    expect(toIsoDate(new Date(1990, 0, 5, 0, 0))).toBe('1990-01-05');
    expect(toIsoDate(new Date(1990, 11, 31, 23, 59))).toBe('1990-12-31');
  });

  it('reads typed dates as day/month/year', () => {
    TestBed.configureTestingModule({ providers: [DayFirstDateAdapter] });
    const adapter = TestBed.inject(DayFirstDateAdapter);

    expect(toIsoDate(adapter.parse('05/10/1990')!)).toBe('1990-10-05');
    expect(toIsoDate(adapter.parse('5/1/1990')!)).toBe('1990-01-05');
    expect(toIsoDate(adapter.parse('25121990')!)).toBe('1990-12-25');
    expect(adapter.parse('')).toBeNull();
    expect(adapter.isValid(adapter.parse('31/02/1990')!)).toBe(false);
    for (const typed of [
      '1990',
      '25-12-1990',
      '25.12.1990',
      '25 12 1990',
      '25/121990',
      '5121990',
    ]) {
      expect(adapter.isValid(adapter.parse(typed)!), typed).toBe(false);
    }
  });
});

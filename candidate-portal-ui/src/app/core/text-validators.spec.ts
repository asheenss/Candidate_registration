import { FormControl } from '@angular/forms';
import { atMostTwoDecimals, hasLetters, isName } from './text-validators';

describe('Text validators', () => {
  it.each(['John', "O'Brien", 'Anne-Marie', 'José María', 'J. R.', 'علي', 'मोहन', '李', ' Sara '])(
    'accepts the name "%s"',
    (name) => expect(isName(name)).toBe(true),
  );

  it.each(['John2', '12345', '-', '.', 'john@example.com', '<b>John</b>', '😀', 'A_B'])(
    'rejects the name "%s"',
    (name) => expect(isName(name)).toBe(false),
  );

  it('counts letters of any alphabet', () => {
    expect(hasLetters(2)('IT')).toBe(true);
    expect(hasLetters(2)('دبي')).toBe(true);
    expect(hasLetters(1)('3M')).toBe(true);
    expect(hasLetters(1)('C#')).toBe(true);
    expect(hasLetters(2)('A1')).toBe(false);
    expect(hasLetters(1)('12345 --- 😀')).toBe(false);
  });

  it.each([
    [null, true],
    [0, true],
    [7.25, true],
    [25000.5, true],
    [7.125, false],
    [0.0000001, false],
  ])('checks the decimals of %s', (value, valid) => {
    expect(new FormControl(value, atMostTwoDecimals).valid).toBe(valid);
  });
});

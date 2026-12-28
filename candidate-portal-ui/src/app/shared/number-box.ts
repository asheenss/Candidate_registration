import { Directive, ElementRef, inject } from '@angular/core';
import { NG_VALIDATORS, ValidationErrors, Validator } from '@angular/forms';

/**
 * Keeps letters and signs out of number boxes. Browsers let some be typed, such as "e", and then report the box as
 * empty, so without this an unreadable entry in an optional box would be lost without a word.
 */
@Directive({
  selector: 'input[type=number][formControlName]',
  providers: [{ provide: NG_VALIDATORS, useExisting: NumberBox, multi: true }],
  host: { '(beforeinput)': 'limitCharacters($event)' },
})
export class NumberBox implements Validator {
  private readonly box = inject<ElementRef<HTMLInputElement>>(ElementRef).nativeElement;

  validate(): ValidationErrors | null {
    return this.box.validity.badInput ? { number: true } : null;
  }

  // Some languages write decimals with a comma.
  protected limitCharacters(event: InputEvent): void {
    if (event.inputType === 'insertText' && /^[^\d.,]$/u.test(event.data ?? '')) {
      event.preventDefault();
    }
  }
}

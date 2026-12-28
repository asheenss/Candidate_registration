import {
  Component,
  DestroyRef,
  ElementRef,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import {
  AbstractControl,
  FormControl,
  FormGroup,
  FormGroupDirective,
  ReactiveFormsModule,
  ValidationErrors,
  ValidatorFn,
  Validators,
} from '@angular/forms';
import { MatAutocompleteModule } from '@angular/material/autocomplete';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { DateAdapter, MAT_DATE_LOCALE, provideNativeDateAdapter } from '@angular/material/core';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { finalize } from 'rxjs';
import { errorMessage, fieldErrors } from '../core/api-error';
import {
  COUNTRIES,
  EMPLOYMENT_STATUSES,
  GENDERS,
  JOB_LOCATIONS,
  NOTICE_PERIODS,
  QUALIFICATIONS,
  VISA_STATUSES,
} from '../core/candidate-options';
import { Candidate } from '../core/candidate.models';
import { CandidateService } from '../core/candidate.service';
import {
  format,
  fullMobileNumber,
  isEmail,
  isMobileNumber,
  isProfile,
  localMobileNumber,
  withScheme,
  hasTooManyMobileDigits,
  MAXIMUM_MOBILE_DIGITS,
} from '../core/contact-validators';
import { DayFirstDateAdapter } from '../core/dates';
import { preparePhoto, toDataUrl } from '../core/photo';
import { atMostTwoDecimals, hasLetters, isName } from '../core/text-validators';
import { CandidateCard } from '../shared/candidate-card';
import { NumberBox } from '../shared/number-box';

const MINIMUM_AGE = 16;
const MAXIMUM_AGE = 100;
const MAXIMUM_EXPERIENCE = 60;
const MAXIMUM_SALARY = 10_000_000;
const MAXIMUM_RESUME_MB = 5;
const MAXIMUM_PHOTO_MB = 10;

/** Messages for the format checks, by field. */
const FORMAT_MESSAGES: Record<string, string> = {
  firstName: 'Use letters only. Spaces, hyphens and apostrophes are fine.',
  lastName: 'Use letters only. Spaces, hyphens and apostrophes are fine.',
  currentLocation: 'Enter a city or area, for example Abu Dhabi.',
  address: 'Enter a full address, for example Villa 12, Al Wasl Road, Dubai.',
  currentJobTitle: 'Enter a job title, for example Software Developer.',
  currentCompany: 'Enter a company name. It must include a letter.',
  technicalSkills: 'List your skills in words, for example C#, Angular, SQL.',
  certifications: 'List your certifications in words, for example PMP, CCNA.',
  additionalComments: 'Write your comments in words.',
  email: 'Enter a valid email address, for example name@example.com.',
  nationality: 'Choose a country from the list.',
  mobileNumber: 'Enter a UAE mobile number, for example 50 123 4567.',
  linkedInProfile: 'Enter your profile link, for example linkedin.com/in/your-name.',
  gitHubProfile: 'Enter your profile link, for example github.com/your-name.',
};

/** The form's sections, with the fields that count towards completing each. */
const SECTIONS = [
  {
    key: 'personal',
    label: 'Personal',
    fields: [
      'firstName',
      'lastName',
      'dateOfBirth',
      'gender',
      'nationality',
      'mobileNumber',
      'email',
      'currentLocation',
      'address',
    ],
  },
  {
    key: 'professional',
    label: 'Professional',
    fields: [
      'currentJobTitle',
      'currentCompany',
      'totalExperience',
      'relevantExperience',
      'currentSalary',
      'expectedSalary',
      'noticePeriod',
      'employmentStatus',
    ],
  },
  {
    key: 'additional',
    label: 'Additional',
    optional: true,
    fields: [
      'highestQualification',
      'technicalSkills',
      'certifications',
      'linkedInProfile',
      'gitHubProfile',
      'additionalComments',
    ],
  },
];

const notBlank: ValidatorFn = (control) =>
  typeof control.value === 'string' && control.value.length > 0 && !control.value.trim()
    ? { required: true }
    : null;

function notMoreThanTotalExperience(control: AbstractControl): ValidationErrors | null {
  const total = control.parent?.get('totalExperience')?.value;
  return control.value != null && total != null && control.value > total
    ? { moreThanTotal: true }
    : null;
}

const requiredText = (maxLength: number, ...others: ValidatorFn[]) =>
  new FormControl('', {
    nonNullable: true,
    validators: [Validators.required, notBlank, Validators.maxLength(maxLength), ...others],
  });

const optionalText = (maxLength: number, ...others: ValidatorFn[]) =>
  new FormControl('', {
    nonNullable: true,
    validators: [Validators.maxLength(maxLength), ...others],
  });

const optionalNumber = (max: number, ...others: ValidatorFn[]) =>
  new FormControl<number | null>(null, [
    Validators.min(0),
    Validators.max(max),
    atMostTwoDecimals,
    ...others,
  ]);

const choice = (...validators: ValidatorFn[]) => new FormControl<string | null>(null, validators);

@Component({
  selector: 'app-registration',
  imports: [
    CandidateCard,
    MatAutocompleteModule,
    MatButtonModule,
    MatCheckboxModule,
    MatDatepickerModule,
    MatIconModule,
    MatInputModule,
    MatProgressBarModule,
    MatSelectModule,
    NumberBox,
    ReactiveFormsModule,
  ],
  providers: [
    provideNativeDateAdapter(),
    { provide: DateAdapter, useClass: DayFirstDateAdapter },
    { provide: MAT_DATE_LOCALE, useValue: 'en-GB' },
  ],
  templateUrl: './registration.html',
  styleUrl: './registration.scss',
})
export class Registration {
  private readonly candidates = inject(CandidateService);
  private readonly snackBar = inject(MatSnackBar);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly formDirective = viewChild(FormGroupDirective);

  protected readonly genders = GENDERS;
  protected readonly noticePeriods = NOTICE_PERIODS;
  protected readonly employmentStatuses = EMPLOYMENT_STATUSES;
  protected readonly visaStatuses = VISA_STATUSES;
  protected readonly jobLocations = JOB_LOCATIONS;
  protected readonly qualifications = QUALIFICATIONS;

  protected readonly latestBirthDate = yearsAgo(MINIMUM_AGE);
  protected readonly earliestBirthDate = yearsAgo(MAXIMUM_AGE);
  protected readonly calendarStart = yearsAgo(30);

  protected readonly form = new FormGroup({
    firstName: requiredText(100, format(isName)),
    lastName: requiredText(100, format(isName)),
    dateOfBirth: new FormControl<Date | null>(null, Validators.required),
    gender: choice(Validators.required),
    nationality: optionalText(
      100,
      format((value) => !!findCountry(value)),
    ),
    mobileNumber: requiredText(20, format(isMobileNumber)),
    email: requiredText(254, format(isEmail)),
    currentLocation: requiredText(100, format(hasLetters(2))),
    address: optionalText(500, format(hasLetters(2))),

    currentJobTitle: requiredText(150, format(hasLetters(2))),
    currentCompany: requiredText(150, format(hasLetters(1))),
    totalExperience: optionalNumber(MAXIMUM_EXPERIENCE, Validators.required),
    relevantExperience: optionalNumber(MAXIMUM_EXPERIENCE, notMoreThanTotalExperience),
    currentSalary: optionalNumber(MAXIMUM_SALARY),
    expectedSalary: optionalNumber(MAXIMUM_SALARY),
    noticePeriod: choice(Validators.required),
    employmentStatus: choice(Validators.required),
    visaStatus: choice(),
    sponsorshipRequired: new FormControl(false, { nonNullable: true }),
    preferredJobLocations: new FormControl<string[]>([], { nonNullable: true }),

    highestQualification: choice(),
    technicalSkills: optionalText(1000, format(hasLetters(1))),
    certifications: optionalText(1000, format(hasLetters(2))),
    linkedInProfile: optionalText(
      300,
      format((value) => isProfile('linkedin', value)),
    ),
    gitHubProfile: optionalText(
      300,
      format((value) => isProfile('github', value)),
    ),
    additionalComments: optionalText(2000, format(hasLetters(2))),
  });

  protected readonly resume = signal<File | null>(null);
  protected readonly resumeError = signal('');
  protected readonly photo = signal<{ content: Blob; address: string } | null>(null);
  protected readonly photoError = signal('');
  protected readonly preparingPhoto = signal(false);
  protected readonly submitting = signal(false);
  /** Set after a successful registration; the confirmation is shown instead of the form. */
  protected readonly registered = signal<Candidate | null>(null);
  protected readonly registeredPhoto = signal('');

  private readonly formChange = toSignal(this.form.events);
  protected readonly progress = computed(() => {
    this.formChange();
    return SECTIONS.map(({ key, label, fields, optional }) => {
      const controls = fields.map((field) => this.form.get(field)!);
      const left = controls.filter((control) => control.invalid).length;
      const status = left ? `${left} to complete` : optional ? 'Optional' : 'Complete';

      // An optional field counts only when it needs correcting, except where the whole section is optional.
      const counted = controls.filter(
        (control) => optional || control.invalid || control.hasValidator(Validators.required),
      );
      const done = counted.filter((control) => control.valid && hasValue(control.value)).length;
      const total = counted.length + (optional ? 1 : 0); // The resume, which is not a form control.
      const percent = Math.round(((done + (optional && this.resume() ? 1 : 0)) / total) * 100);
      return { key, label, status, percent, complete: left === 0 && !optional };
    });
  });

  /** The countries that match what is typed, by name or by initials such as "UAE". */
  protected readonly countries = computed(() => {
    this.formChange();
    const typed = this.form.controls.nationality.value.trim().toLowerCase();
    // After a choice the whole list is offered again, so the choice can be changed.
    if (!typed || findCountry(typed)) return COUNTRIES;
    return COUNTRIES.filter(
      (country) => country.toLowerCase().includes(typed) || initials(country) === typed,
    );
  });

  constructor() {
    const { totalExperience, relevantExperience } = this.form.controls;
    totalExperience.valueChanges
      .pipe(takeUntilDestroyed())
      .subscribe(() => relevantExperience.updateValueAndValidity());

    // Messages about this form should not follow the user to another page.
    inject(DestroyRef).onDestroy(() => this.snackBar.dismiss());
  }

  /** The message for a field's first problem. */
  protected error(field: keyof typeof this.form.controls): string {
    const errors = this.form.controls[field].errors;
    if (!errors) return '';
    if (errors['server']) return errors['server'];
    if (errors['matDatepickerParse'])
      return 'Enter the date as day/month/year, for example 25/12/1990.';
    if (errors['number']) return 'Enter a number, for example 5 or 7.5.';
    if (errors['required']) return 'This field is required.';
    if (field === 'mobileNumber' && hasTooManyMobileDigits(this.form.controls[field].value))
      return `Enter no more than ${MAXIMUM_MOBILE_DIGITS} digits after +971.`;
    if (errors['maxlength'])
      return `Use ${errors['maxlength'].requiredLength} characters or fewer.`;
    if (errors['format']) return FORMAT_MESSAGES[field];
    if (errors['min']) return 'Enter 0 or more.';
    if (errors['max']) return `Enter ${errors['max'].max.toLocaleString('en')} or less.`;
    if (errors['decimals']) return 'Use no more than 2 decimal places.';
    if (errors['moreThanTotal']) return 'This cannot be more than your total experience.';
    if (errors['matDatepickerMax']) return `You must be at least ${MINIMUM_AGE} years old.`;
    if (errors['matDatepickerMin'])
      return 'Enter your own date of birth. This one is too long ago.';
    return 'Enter a valid value.';
  }

  /** True when a field has a value that passed its checks. */
  protected isConfirmed(field: keyof typeof this.form.controls): boolean {
    const { value, valid } = this.form.controls[field];
    return valid && hasValue(value);
  }

  /** Lets only 8 digits and 2 slashes be typed in a date. Pasted text is kept, and explained if it is not a date. */
  protected limitDateCharacters(event: InputEvent): void {
    if (event.inputType !== 'insertText' || !/^.$/u.test(event.data ?? '')) return;
    const typed = valueAfter(event);
    const digits = typed.replace(/\D/g, '').length;
    const slashes = typed.split('/').length - 1;
    if (!/[\d/]/.test(event.data!) || digits > 8 || slashes > 2) {
      event.preventDefault();
    }
  }

  /** Stops typing at the limit. A longer number that is pasted or suggested by the keyboard is kept and explained, because cutting it could hide a mistake. */
  protected limitMobileDigits(event: InputEvent): void {
    if (event.inputType !== 'insertText' || !/^\d$/.test(event.data ?? '')) return;
    if (hasTooManyMobileDigits(valueAfter(event))) {
      event.preventDefault();
    }
  }

  /** The +971 is shown in front of the box, so it is removed from a number typed or pasted with it. */
  protected tidyMobileNumber(): void {
    const { mobileNumber } = this.form.controls;
    const tidied = localMobileNumber(mobileNumber.value);
    if (tidied !== mobileNumber.value) mobileNumber.setValue(tidied);
  }

  protected selectResume(input: HTMLInputElement): void {
    const file = input.files?.[0];
    input.value = ''; // Lets the same file be chosen again after it is removed.
    if (!file) return;

    if (!/\.(pdf|docx?)$/i.test(file.name)) {
      this.resumeError.set('Choose a PDF, DOC or DOCX file.');
    } else if (file.size > MAXIMUM_RESUME_MB * 1024 * 1024) {
      this.resumeError.set(`Choose a file of ${MAXIMUM_RESUME_MB} MB or smaller.`);
    } else if (file.size === 0) {
      this.resumeError.set('This file is empty. Choose another one.');
    } else {
      this.resumeError.set('');
      this.resume.set(file);
    }
  }

  protected removeResume(): void {
    this.resume.set(null);
    this.resumeError.set('');
  }

  protected async selectPhoto(input: HTMLInputElement): Promise<void> {
    const file = input.files?.[0];
    input.value = '';
    if (!file) return;

    if (!/\.(jpe?g|png)$/i.test(file.name)) {
      this.photoError.set('Choose a JPG or PNG photo.');
      return;
    }
    if (file.size > MAXIMUM_PHOTO_MB * 1024 * 1024) {
      this.photoError.set(`Choose a photo of ${MAXIMUM_PHOTO_MB} MB or smaller.`);
      return;
    }

    this.photoError.set('');
    this.preparingPhoto.set(true);
    try {
      const content = await preparePhoto(file);
      this.photo.set({ content, address: await toDataUrl(content) });
    } catch {
      this.photoError.set('This photo cannot be opened. Choose another one.');
    } finally {
      this.preparingPhoto.set(false);
    }
  }

  protected removePhoto(): void {
    this.photo.set(null);
    this.photoError.set('');
  }

  protected goTo(section: string): void {
    const element = this.host.nativeElement.querySelector<HTMLElement>(`#section-${section}`);
    element?.scrollIntoView();
    element?.focus({ preventScroll: true });
  }

  protected reset(): void {
    this.formDirective()?.resetForm();
    this.removeResume();
    this.removePhoto();
  }

  protected submit(): void {
    if (this.submitting() || this.preparingPhoto()) return;
    this.tidyMobileNumber(); // Enter submits without leaving the field.

    if (this.form.invalid) {
      this.form.markAllAsTouched();
      this.notify('Please correct the highlighted fields.');
      this.focusFirstInvalidField();
      return;
    }

    this.snackBar.dismiss();
    this.submitting.set(true);
    const values = this.form.getRawValue();
    values.nationality = findCountry(values.nationality) ?? '';
    values.mobileNumber = fullMobileNumber(values.mobileNumber);
    values.linkedInProfile = withScheme(values.linkedInProfile);
    values.gitHubProfile = withScheme(values.gitHubProfile);
    this.candidates
      .register(values, this.resume(), this.photo()?.content ?? null)
      .pipe(finalize(() => this.submitting.set(false)))
      .subscribe({
        next: (candidate) => {
          this.registeredPhoto.set(this.photo()?.address ?? '');
          this.reset();
          this.registered.set(candidate);
          window.scrollTo({ top: 0 });
        },
        error: (error: unknown) => {
          this.showServerErrors(fieldErrors(error));
          this.notify(errorMessage(error));
        },
      });
  }

  protected registerAnother(): void {
    this.registered.set(null);
  }

  private showServerErrors(errors: Record<string, string>): void {
    for (const [field, message] of Object.entries(errors)) {
      if (field === 'resume') {
        this.resumeError.set(message);
      } else if (field === 'photo') {
        this.photoError.set(message);
      } else {
        const control = this.form.get(field);
        control?.setErrors({ server: message });
        control?.markAsTouched();
      }
    }
    if (Object.keys(errors).length > 0) {
      this.focusFirstInvalidField();
    }
  }

  private focusFirstInvalidField(): void {
    this.host.nativeElement
      .querySelector<HTMLElement>('input.ng-invalid, textarea.ng-invalid, mat-select.ng-invalid')
      ?.focus();
  }

  private notify(message: string): void {
    this.snackBar.open(message, 'Close', { duration: 8000 });
  }
}

/** What a box will contain once the text being typed is in it. */
function valueAfter(event: InputEvent): string {
  const { value, selectionStart, selectionEnd } = event.target as HTMLInputElement;
  const start = selectionStart ?? value.length;
  const end = selectionEnd ?? value.length;
  return value.slice(0, start) + event.data + value.slice(end);
}

const hasValue = (value: unknown) =>
  typeof value === 'string' ? value.trim() !== '' : value !== null;

function findCountry(value: string): string | undefined {
  const name = value.trim().toLowerCase();
  return COUNTRIES.find((country) => country.toLowerCase() === name);
}

/** "United Arab Emirates" gives "uae". */
const initials = (country: string) => country.replace(/[^A-Z]/g, '').toLowerCase();

function yearsAgo(years: number): Date {
  const date = new Date();
  return new Date(date.getFullYear() - years, date.getMonth(), date.getDate());
}

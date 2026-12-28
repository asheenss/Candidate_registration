import { HttpTestingController } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FormGroup } from '@angular/forms';
import { environment } from '../../environments/environment';
import { button, candidate, testProviders, text } from '../testing';
import { Registration } from './registration';

const url = `${environment.apiUrl}/candidates`;

describe('Registration', () => {
  let fixture: ComponentFixture<Registration>;
  let page: HTMLElement;
  let form: FormGroup;
  let http: HttpTestingController;

  beforeEach(async () => {
    window.scrollTo = vi.fn();
    TestBed.configureTestingModule({ imports: [Registration], providers: testProviders });
    fixture = TestBed.createComponent(Registration);
    page = fixture.nativeElement;
    form = fixture.componentInstance['form'];
    http = TestBed.inject(HttpTestingController);
    await fixture.whenStable();
  });

  afterEach(() => http.verify());

  function fillValidForm(): void {
    form.patchValue({
      firstName: 'John',
      lastName: 'Doe',
      dateOfBirth: new Date(1990, 4, 10),
      gender: 'Male',
      mobileNumber: '0501234567',
      email: 'john@example.com',
      currentLocation: 'Abu Dhabi',
      currentJobTitle: 'Software Developer',
      currentCompany: 'ABC Technologies',
      totalExperience: 8,
      noticePeriod: '30 Days',
      employmentStatus: 'Currently Employed',
      preferredJobLocations: ['Dubai', 'Remote'],
    });
  }

  async function submit(): Promise<void> {
    page.querySelector('form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
  }

  it('starts empty, with all three sections', () => {
    expect(
      Array.from(page.querySelectorAll('h2')).map((h) => h.lastChild?.textContent?.trim()),
    ).toEqual(['Personal Information', 'Professional Information', 'Additional Information']);
    expect(form.pristine).toBe(true);
    expect(form.valid).toBe(false);
  });

  it('shows required messages and sends nothing when the form is incomplete', async () => {
    await submit();

    const invalid = Object.keys(form.controls).filter((name) =>
      form.get(name)!.hasError('required'),
    );
    expect(invalid).toEqual([
      'firstName',
      'lastName',
      'dateOfBirth',
      'gender',
      'mobileNumber',
      'email',
      'currentLocation',
      'currentJobTitle',
      'currentCompany',
      'totalExperience',
      'noticePeriod',
      'employmentStatus',
    ]);
    expect(page.querySelectorAll('mat-error').length).toBe(invalid.length);
    http.expectNone(url);
  });

  it('shows what is left to complete and fills in the card while typing', async () => {
    const progress = () =>
      Array.from(page.querySelectorAll<HTMLElement>('aside nav small')).map(text);
    const percentages = () =>
      Array.from(page.querySelectorAll<HTMLElement>('aside nav strong')).map(text);
    expect(progress()).toEqual(['7 to complete', '5 to complete', 'Optional']);
    expect(percentages()).toEqual(['0%', '0%', '0%']);

    form.patchValue({ firstName: 'John', lastName: 'Doe', email: 'not an email' });
    await fixture.whenStable();
    expect(percentages()).toEqual(['29%', '0%', '0%']); // Two of seven.

    fillValidForm();
    form.patchValue({ gitHubProfile: 'not a link' });
    await fixture.whenStable();

    expect(progress()).toEqual(['Complete', 'Complete', '1 to complete']);
    expect(percentages()).toEqual(['100%', '100%', '0%']);
    const card = text(page.querySelector<HTMLElement>('app-candidate-card')!);
    expect(card).toContain('JD');
    expect(card).toContain('John Doe');
    expect(card).toContain('30 Days');

    form.patchValue({ nationality: 'Atlantis', gitHubProfile: '', technicalSkills: 'Angular' });
    fixture.componentInstance['resume'].set(new File(['cv'], 'cv.pdf'));
    await fixture.whenStable();
    expect(progress()).toEqual(['1 to complete', 'Complete', 'Optional']);
    expect(percentages()).toEqual(['88%', '100%', '29%']); // Never 100% while something is wrong.
  });

  it.each([
    ['john@example.com', true],
    ['first.last+tag@mail.example.co', true],
    ['john', false],
    ['john@example', false],
    ['john doe@example.com', false],
  ])('checks the email address %s', (email, valid) => {
    form.get('email')!.setValue(email);
    expect(form.get('email')!.valid).toBe(valid);
  });

  it('does not accept more relevant than total experience, whichever is changed last', () => {
    form.patchValue({ totalExperience: 5, relevantExperience: 6 });
    expect(form.get('relevantExperience')!.hasError('moreThanTotal')).toBe(true);

    form.patchValue({ totalExperience: 7 });
    expect(form.get('relevantExperience')!.valid).toBe(true);
  });

  it('sends the details, then shows the candidate ID and empties the form', async () => {
    fillValidForm();
    await submit();

    const request = http.expectOne({ method: 'POST', url });
    const body = request.request.body as FormData;
    expect(body.get('dateOfBirth')).toBe('1990-05-10');
    expect(body.getAll('preferredJobLocations')).toEqual(['Dubai', 'Remote']);
    expect(body.has('visaStatus')).toBe(false);
    expect(body.get('sponsorshipRequired')).toBe('false');

    request.flush(candidate);
    await fixture.whenStable();

    expect(text(page)).toContain('Registration complete');
    expect(text(page.querySelector<HTMLElement>('.candidate-id')!)).toBe('CAND-0001');
    expect(form.get('firstName')!.value).toBe('');
    expect(page.querySelector('.badge, .new')).toBeNull(); // The decision is for administrators only.

    button(page, 'Register another').click();
    await fixture.whenStable();
    expect(page.querySelector('form')).not.toBeNull();
    expect(page.querySelector('mat-error')).toBeNull();
  });

  it('confirms valid contact details, explains invalid ones, and completes links', async () => {
    fillValidForm();
    form.patchValue({
      linkedInProfile: 'linkedin.com/company/acme',
      gitHubProfile: 'github.com/john',
    });
    form.markAllAsTouched();
    await fixture.whenStable();
    const confirmed = (name: string) =>
      !!page
        .querySelector(`[formControlName="${name}"]`)!
        .closest('mat-form-field')!
        .querySelector('.confirmed');
    for (const name of ['firstName', 'dateOfBirth', 'totalExperience', 'email', 'gitHubProfile']) {
      expect(confirmed(name), name).toBe(true);
    }
    expect(confirmed('linkedInProfile')).toBe(false);
    expect(confirmed('address')).toBe(false); // Empty.
    expect(text(page.querySelector<HTMLElement>('mat-error')!)).toContain(
      'linkedin.com/in/your-name',
    );

    form.patchValue({ linkedInProfile: 'linkedin.com/in/john' });
    await submit();
    const request = http.expectOne(url);
    const body = request.request.body as FormData;
    expect(body.get('linkedInProfile')).toBe('https://linkedin.com/in/john');
    expect(body.get('gitHubProfile')).toBe('https://github.com/john');
    request.flush(candidate);
  });

  it('offers the countries that match what is typed, and accepts only those', async () => {
    const nationality = form.get('nationality')!;
    const offered = async (typed: string) => {
      nationality.setValue(typed);
      await fixture.whenStable();
      return fixture.componentInstance['countries']();
    };
    expect((await offered('')).length).toBeGreaterThan(190);
    expect(await offered('emir')).toEqual(['United Arab Emirates']);
    expect(await offered('uae')).toEqual(['United Arab Emirates']);
    expect(nationality.valid).toBe(false);
    expect(await offered('Atlantis')).toEqual([]);
    expect(nationality.valid).toBe(false);
    nationality.setValue('india');
    expect(nationality.valid).toBe(true);
  });

  it('shows +971 in front of the mobile number and sends it with the number', async () => {
    fillValidForm();
    form.patchValue({ nationality: 'india', mobileNumber: '+971 501234567' });
    const input = page.querySelector<HTMLInputElement>('[formControlName="mobileNumber"]')!;
    expect(text(input.closest<HTMLElement>('mat-form-field')!)).toContain('+971');
    input.dispatchEvent(new Event('blur'));
    expect(input.value).toBe('50 123 4567');

    await submit();
    const request = http.expectOne(url);
    const body = request.request.body as FormData;
    expect(body.get('mobileNumber')).toBe('+971501234567');
    expect(body.get('nationality')).toBe('India');
    request.flush(candidate);
  });

  it('lets only digits and "/" be typed in the date of birth', async () => {
    const input = page.querySelector<HTMLInputElement>('[formControlName="dateOfBirth"]')!;
    const type = (data: string) =>
      input.dispatchEvent(
        new InputEvent('beforeinput', { inputType: 'insertText', data, cancelable: true }),
      );
    expect(['0', '9', '/'].map(type)).toEqual([true, true, true]);
    expect(['a', '-', '.', ' '].map(type)).toEqual([false, false, false, false]);

    input.value = '25121990';
    expect(['/', '1'].map(type)).toEqual([true, false]); // No ninth digit.
    input.value = '25/12/19';
    expect(['9', '/'].map(type)).toEqual([true, false]); // No third slash.
    input.value = '25/12/1990';
    input.setSelectionRange(9, 10);
    expect(type('1')).toBe(true); // Replaces the selected digit.

    input.value = '25-12-1990'; // Pasted.
    input.dispatchEvent(new Event('input'));
    input.dispatchEvent(new Event('blur'));
    await fixture.whenStable();
    expect(text(page.querySelector<HTMLElement>('mat-error')!)).toContain('25/12/1990');
  });

  it('stops typing after 10 mobile digits and explains a longer pasted number', async () => {
    const input = page.querySelector<HTMLInputElement>('[formControlName="mobileNumber"]')!;
    const type = (value: string, data: string) => {
      input.value = value;
      input.setSelectionRange(value.length, value.length);
      return input.dispatchEvent(
        new InputEvent('beforeinput', { inputType: 'insertText', data, cancelable: true }),
      );
    };
    expect(type('050123456', '7')).toBe(true);
    expect(type('0501234567', '8')).toBe(false);
    expect(type('+97105012345', '6')).toBe(true);
    expect(type('', '05012345678')).toBe(true); // A keyboard suggestion, explained below.

    form.patchValue({ mobileNumber: '05012345678' });
    form.get('mobileNumber')!.markAsTouched();
    await fixture.whenStable();
    expect(text(page.querySelector<HTMLElement>('mat-error')!)).toBe(
      'Enter no more than 10 digits after +971.',
    );
  });

  it('shows that salaries are in AED', () => {
    for (const name of ['currentSalary', 'expectedSalary']) {
      const input = page.querySelector(`[formControlName="${name}"]`)!;
      expect(text(input.closest<HTMLElement>('mat-form-field')!)).toContain('AED');
    }
  });

  it.each([
    ['firstName', 'J0hn', 'Use letters only.'],
    ['lastName', '12345', 'Use letters only.'],
    ['currentLocation', '1', 'Enter a city or area'],
    ['address', '12345', 'Enter a full address'],
    ['currentJobTitle', '--', 'Enter a job title'],
    ['currentCompany', '2026', 'Enter a company name.'],
    ['technicalSkills', '...', 'List your skills in words'],
    ['certifications', '1 2 3', 'List your certifications in words'],
    ['additionalComments', '???', 'Write your comments in words.'],
    ['totalExperience', 5.125, 'Use no more than 2 decimal places.'],
    ['currentSalary', -1, 'Enter 0 or more.'],
    ['expectedSalary', 10_000_001, 'Enter 10,000,000 or less.'],
  ])(
    'explains what is wrong with %s "%s", also when it is optional',
    async (name, value, message) => {
      fillValidForm();
      form.patchValue({ [name]: value });
      await submit();

      http.expectNone(url);
      expect(Array.from(page.querySelectorAll<HTMLElement>('mat-error')).map(text)).toEqual([
        expect.stringContaining(message),
      ]);
    },
  );

  it('does not lose an unreadable number in an optional box', async () => {
    fillValidForm();
    const input = page.querySelector<HTMLInputElement>('[formControlName="currentSalary"]')!;
    const type = (data: string) =>
      input.dispatchEvent(
        new InputEvent('beforeinput', { inputType: 'insertText', data, cancelable: true }),
      );
    expect(['5', '.', 'e', '-', '+'].map(type)).toEqual([true, true, false, false, false]);

    Object.defineProperty(input, 'validity', { value: { badInput: true } }); // As for "12..5".
    input.dispatchEvent(new Event('input'));
    await submit();

    http.expectNone(url);
    expect(text(page.querySelector<HTMLElement>('mat-error')!)).toContain('Enter a number');
  });

  it('sends whether sponsorship is required, and starts again without it', async () => {
    fillValidForm();
    page.querySelector<HTMLElement>('mat-checkbox input')!.click();
    await submit();

    const request = http.expectOne(url);
    expect((request.request.body as FormData).get('sponsorshipRequired')).toBe('true');
    request.flush(candidate);
    await fixture.whenStable();
    expect(form.get('sponsorshipRequired')!.value).toBe(false);
  });

  it('gives every box an icon', () => {
    const fields = Array.from(page.querySelectorAll('mat-form-field'));
    expect(fields.length).toBe(Object.keys(form.controls).length - 1); // Not the checkbox.
    expect(fields.filter((field) => !field.querySelector('[matIconPrefix]'))).toEqual([]);
  });

  it('ignores a second submission while the first is being saved', async () => {
    fillValidForm();
    await submit();
    expect(button(page, 'Submitting').disabled).toBe(true);
    expect(page.querySelector('mat-progress-bar')).not.toBeNull();
    await submit();

    http.expectOne(url).flush(candidate); // Fails if there were two.
  });

  it('keeps the entered data and marks what is already registered', async () => {
    fillValidForm();
    await submit();
    http.expectOne(url).flush(
      {
        title: 'A registration with this mobile number already exists.',
        errors: { MobileNumber: ['This mobile number is already registered.'] },
      },
      { status: 409, statusText: 'Conflict' },
    );
    await fixture.whenStable();

    expect(document.body.textContent).toContain(
      'A registration with this mobile number already exists.',
    );
    expect(Array.from(page.querySelectorAll<HTMLElement>('mat-error')).map(text)).toEqual([
      'This mobile number is already registered.',
    ]);
    expect(form.get('firstName')!.value).toBe('John');
    expect(button(page, 'Submit registration').disabled).toBe(false);
  });

  it('shows validation messages from the server next to the fields', async () => {
    fillValidForm();
    await submit();
    http.expectOne(url).flush(
      {
        title: 'Invalid',
        errors: { Email: ['This domain is not accepted.'], Resume: ['Bad file.'] },
      },
      { status: 400, statusText: 'Bad Request' },
    );
    await fixture.whenStable();

    expect(text(page.querySelector<HTMLElement>('mat-error')!)).toBe(
      'This domain is not accepted.',
    );
    expect(text(page)).toContain('Bad file.');
  });

  it.each([
    ['cv.pdf', 100, ''],
    ['CV.DOCX', 100, ''],
    ['cv.exe', 100, 'Choose a PDF, DOC or DOCX file.'],
    ['cv.pdf', 5 * 1024 * 1024 + 1, 'Choose a file of 5 MB or smaller.'],
    ['cv.pdf', 0, 'This file is empty. Choose another one.'],
  ])('checks the resume %s of %d bytes', async (name, size, message) => {
    const file = new File([new Uint8Array(size)], name);
    fixture.componentInstance['selectResume']({
      files: [file],
      value: name,
    } as unknown as HTMLInputElement);
    await fixture.whenStable();

    expect(fixture.componentInstance['resumeError']()).toBe(message);
    expect(text(page).includes(name)).toBe(message === '');
  });

  describe('photo', () => {
    const choose = async (name: string, size = 100) => {
      const file = new File([new Uint8Array(size)], name);
      await fixture.componentInstance['selectPhoto']({
        files: [file],
        value: name,
      } as unknown as HTMLInputElement);
      await fixture.whenStable();
    };

    beforeEach(() => {
      const context = { fillRect: vi.fn(), drawImage: vi.fn() };
      vi.spyOn(HTMLCanvasElement.prototype, 'getContext').mockReturnValue(context as never);
      vi.spyOn(HTMLCanvasElement.prototype, 'toBlob').mockImplementation((done, type) =>
        done(new Blob(['small'], { type })),
      );
      vi.stubGlobal('createImageBitmap', async () => ({
        width: 800,
        height: 1000,
        close: vi.fn(),
      }));
    });

    afterEach(() => {
      vi.restoreAllMocks();
      vi.unstubAllGlobals();
    });

    it('is shown on the card, sent, and kept for the finished card', async () => {
      await choose('Me.JPG');
      const card = () => page.querySelector<HTMLImageElement>('app-candidate-card img')?.src;
      const address = 'data:image/jpeg;base64,' + btoa('small');
      expect(card()).toBe(address);
      expect(page.querySelector<HTMLImageElement>('.upload img')!.src).toBe(address);

      fillValidForm();
      await submit();
      const request = http.expectOne(url);
      const sent = (request.request.body as FormData).get('photo') as File;
      expect([sent.name, sent.type, sent.size]).toEqual(['photo.jpg', 'image/jpeg', 5]);
      request.flush(candidate);
      await fixture.whenStable();

      expect(card()).toBe(address);
      button(page, 'Register another').click();
      await fixture.whenStable();
      expect(card()).toBeUndefined();
    });

    it('can be removed, and is optional', async () => {
      await choose('me.png');
      page.querySelector<HTMLElement>('[aria-label="Remove photo"]')!.click();
      fillValidForm();
      await submit();

      const request = http.expectOne(url);
      expect((request.request.body as FormData).has('photo')).toBe(false);
      request.flush(candidate);
    });

    it.each([
      ['me.heic', 100, 'Choose a JPG or PNG photo.'],
      ['me.jpg', 10 * 1024 * 1024 + 1, 'Choose a photo of 10 MB or smaller.'],
      ['broken.jpg', 100, 'This photo cannot be opened. Choose another one.'],
    ])('explains why %s of %d bytes is not accepted', async (name, size, message) => {
      vi.stubGlobal('createImageBitmap', async () => Promise.reject(new Error('Not a picture')));
      await choose(name, size);

      expect(text(page)).toContain(message);
      expect(page.querySelector('.upload img')).toBeNull();
      expect(button(page, 'Submit registration').disabled).toBe(false);
    });
  });
});

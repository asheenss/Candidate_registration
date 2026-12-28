import {
  fullMobileNumber,
  hasTooManyMobileDigits,
  isEmail,
  isMobileNumber,
  isProfile,
  localMobileNumber,
  withScheme,
} from './contact-validators';

describe('Contact details', () => {
  it.each(['john@example.com', ' first.last+tag@mail.example.co ', "o'neil@a-b.ae"])(
    'accepts the email %s',
    (value) => expect(isEmail(value)).toBe(true),
  );
  it.each([
    'john',
    'john@example',
    'john doe@example.com',
    '.john@example.com',
    'john.@example.com',
    'jo..hn@example.com',
    'john@-example.com',
    'john@example..com',
    'a@b@example.com',
  ])('rejects the email %s', (value) => expect(isEmail(value)).toBe(false));

  it.each(['501234567', '050 123 4567', '971501234567', '+971 (50) 123-4567', '00971501234567'])(
    'accepts the mobile number %s',
    (value) => {
      expect(isMobileNumber(value)).toBe(true);
      expect(localMobileNumber(value)).toBe('50 123 4567');
      expect(fullMobileNumber(value)).toBe('+971501234567');
    },
  );
  it.each([
    '1234567',
    '050123456',
    '05012345678',
    '+9710501234567',
    '+97141234567',
    '+447946095812',
    'call me',
  ])('rejects the mobile number %s', (value) => expect(isMobileNumber(value)).toBe(false));

  it.each([
    'https://www.linkedin.com/in/john-doe-123/',
    'https://ae.linkedin.com/in/john?locale=ar',
    'linkedin.com/in/john',
    'https://linkedin.com/in/محمد-علي',
  ])('accepts the LinkedIn profile %s', (value) => expect(isProfile('linkedin', value)).toBe(true));
  it.each([
    'https://linkedin.com',
    'https://linkedin.com/company/acme',
    'https://linkedin.com/in/',
    'https://linkedin.com.evil.example/in/john',
    'https://notlinkedin.com/in/john',
    'javascript:alert(1)//linkedin.com/in/john',
    'john',
  ])('rejects the LinkedIn profile %s', (value) =>
    expect(isProfile('linkedin', value)).toBe(false),
  );

  it.each(['https://github.com/john-doe', 'github.com/john/', 'https://github.com/john?tab=stars'])(
    'accepts the GitHub profile %s',
    (value) => expect(isProfile('github', value)).toBe(true),
  );
  it.each([
    'https://github.com',
    'https://github.com/-john',
    'https://github.com/john--doe',
    'https://github.com/john/project',
    `https://github.com/${'a'.repeat(40)}`,
    'https://gitlab.com/john',
  ])('rejects the GitHub profile %s', (value) => expect(isProfile('github', value)).toBe(false));

  it.each([
    ['0501234567', false],
    ['+971 050 123 4567', false],
    ['00971501234567', false],
    ['05012345678', true],
    ['+971 050 123 45678', true],
  ])('counts the digits of %s without the country code', (value, tooMany) =>
    expect(hasTooManyMobileDigits(value)).toBe(tooMany),
  );

  it('adds https:// only when it is missing', () => {
    expect(withScheme(' github.com/john ')).toBe('https://github.com/john');
    expect(withScheme('http://github.com/john')).toBe('http://github.com/john');
    expect(withScheme('')).toBe('');
  });
});

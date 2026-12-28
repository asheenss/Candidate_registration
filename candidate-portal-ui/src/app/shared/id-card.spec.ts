import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '../../environments/environment';
import { candidate, testProviders } from '../testing';
import { IdCard, wrapText } from './id-card';

describe('ID card', () => {
  beforeEach(() => TestBed.configureTestingModule({ providers: testProviders }));

  const measure = (text: string) => text.length;

  it.each([
    ['Software Developer', 20, ['Software Developer']],
    ['Senior Software Developer', 16, ['Senior Software', 'Developer']],
    ['a verylongword b', 5, ['a', 'veryl', 'ongwo', 'rd b']],
    ['', 5, []],
  ])('wraps "%s" at %d', (text, width, lines) => {
    expect(wrapText(text, width, measure)).toEqual(lines);
  });

  it('draws the details and the status, and saves a PNG', async () => {
    const written: string[] = [];
    const context = new Proxy({} as Record<string, unknown>, {
      get: (target, name: string) =>
        target[name] ??
        ((text: string) => {
          if (name === 'fillText') written.push(text);
          return { width: String(text).length * 8 };
        }),
    });
    Object.defineProperty(document, 'fonts', {
      configurable: true,
      value: { load: () => Promise.reject(new Error('Offline')) },
    });
    vi.spyOn(HTMLCanvasElement.prototype, 'getContext').mockReturnValue(context as never);
    vi.spyOn(HTMLCanvasElement.prototype, 'toBlob').mockImplementation((done, type) =>
      done(new Blob(['image'], { type })),
    );
    URL.createObjectURL = vi.fn(() => 'blob:card');
    URL.revokeObjectURL = vi.fn();
    let fileName = '';
    vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (
      this: HTMLAnchorElement,
    ) {
      fileName = this.download;
    });

    await TestBed.inject(IdCard).download({ ...candidate, status: 'Selected' });

    expect(fileName).toBe('CAND-0001-id-card.png');
    expect(vi.mocked(URL.createObjectURL).mock.calls[0][0]).toHaveProperty('type', 'image/png');
    expect(
      TestBed.inject(HttpTestingController).expectOne(
        `${environment.apiUrl}/candidates/CAND-0001/id-card-downloads`,
      ).request.method,
    ).toBe('POST');
    expect(written).toEqual([
      'JD',
      'Selected',
      'John Doe',
      'Software Developer',
      'ABC Technologies',
      'Location',
      'Abu Dhabi',
      'Experience',
      '8 years',
      'Notice period',
      '30 Days',
      'CAND-0001',
    ]);
    vi.restoreAllMocks();
  });

  it('is not made without the photo when loading that fails', async () => {
    const save = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => {});

    const download = TestBed.inject(IdCard).download({ ...candidate, hasPhoto: true });
    TestBed.inject(HttpTestingController)
      .expectOne(`${environment.apiUrl}/candidates/CAND-0001/photo`)
      .flush(null, { status: 503, statusText: 'Unavailable' });
    await download;

    expect(save).not.toHaveBeenCalled();
    expect(document.body.textContent).toContain('The ID card could not be created.');
    vi.restoreAllMocks();
  });

  it('says so when the image cannot be created', async () => {
    vi.spyOn(HTMLCanvasElement.prototype, 'getContext').mockReturnValue(null);
    Object.defineProperty(document, 'fonts', {
      configurable: true,
      value: { load: async () => [] },
    });

    await TestBed.inject(IdCard).download(candidate);

    expect(document.body.textContent).toContain('The ID card could not be created.');
    vi.restoreAllMocks();
  });
});

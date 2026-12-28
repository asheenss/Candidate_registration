import { HttpTestingController } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { environment } from '../../environments/environment';
import { button, candidate, testProviders, text } from '../testing';
import { Details } from './details';

const url = `${environment.apiUrl}/candidates/CAND-0001`;

describe('Details', () => {
  let fixture: ComponentFixture<Details>;
  let page: HTMLElement;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [Details], providers: testProviders });
    fixture = TestBed.createComponent(Details);
    fixture.componentRef.setInput('id', 'CAND-0001');
    page = fixture.nativeElement;
    http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
  });

  afterEach(() => http.verify());

  it.each([
    [true, 'Yes'],
    [false, 'No'],
    [null, '—'], // Registered before this was asked.
  ])('shows sponsorship %s as "%s"', async (sponsorshipRequired, shown) => {
    http.expectOne(url).flush({ ...candidate, sponsorshipRequired });
    await fixture.whenStable();

    const term = Array.from(page.querySelectorAll('dt')).find(
      (dt) => text(dt) === 'Sponsorship required',
    )!;
    expect(text(term.nextElementSibling as HTMLElement)).toBe(shown);
  });

  it('shows everything the candidate submitted', async () => {
    http.expectOne(url).flush(candidate);
    await fixture.whenStable();

    const content = text(page);
    for (const expected of [
      'John Doe',
      'CAND-0001',
      '10 May 1990',
      'john@example.com',
      '25,000',
      'Dubai, Remote',
      'C#, Angular',
      'john-cv.pdf',
    ]) {
      expect(content).toContain(expected);
    }
    expect(page.querySelector('a[href="https://linkedin.com/in/john"]')).not.toBeNull();
  });

  it('shows the photo, or the initials when it cannot be loaded', async () => {
    http.expectOne(url).flush({ ...candidate, hasPhoto: true });
    await vi.waitFor(() =>
      http.expectOne(`${url}/photo`).flush(new Blob(['me'], { type: 'image/jpeg' })),
    );
    expect(text(page.querySelector<HTMLElement>('.initials')!)).toBe('JD');

    await vi.waitFor(() =>
      expect(page.querySelector<HTMLImageElement>('.photo')?.src).toBe(
        'data:image/jpeg;base64,' + btoa('me'),
      ),
    );
  });

  it('downloads the resume', async () => {
    URL.createObjectURL = vi.fn(() => 'blob:resume');
    URL.revokeObjectURL = vi.fn();
    const click = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => {});
    http.expectOne(url).flush(candidate);
    await fixture.whenStable();

    button(page, 'Download resume').click();
    http.expectOne(`${url}/resume`).flush(new Blob(['%PDF-']));

    expect(click).toHaveBeenCalledOnce();
    click.mockRestore();
  });

  it('shortlists the candidate and offers the other decisions', async () => {
    http.expectOne(url).flush(candidate);
    await fixture.whenStable();
    expect(text(page.querySelector<HTMLElement>('.page-header .tag')!)).toBe('New');
    expect(page.querySelector('.badge')).toBeNull();
    expect(text(page.querySelector<HTMLElement>('app-candidate-card .new')!)).toBe('New');

    button(page, 'Shortlist').click();
    await fixture.whenStable();
    expect(button(page, 'Reject').disabled).toBe(true); // Until the first decision is saved.
    const request = http.expectOne({ method: 'PUT', url: `${url}/status` });
    expect(request.request.body).toEqual({ status: 'Shortlisted' });
    request.flush({ ...candidate, status: 'Shortlisted' });
    await fixture.whenStable();

    expect(text(page.querySelector<HTMLElement>('.page-header .tag')!)).toBe('Shortlisted');
    expect(text(page.querySelector<HTMLElement>('.badge')!)).toBe('Shortlisted');
    expect(page.querySelector('app-candidate-card .new')).toBeNull();
    expect(Array.from(page.querySelectorAll<HTMLElement>('.decisions button')).map(text)).toEqual([
      'how_to_regSelect',
      'person_offReject',
      'undoMove back to New',
      'deleteDelete',
    ]);
    expect(document.body.textContent).toContain('John Doe was shortlisted.');
  });

  it('keeps the old status when a decision cannot be saved', async () => {
    http.expectOne(url).flush(candidate);
    await fixture.whenStable();

    button(page, 'Reject').click();
    http
      .expectOne(`${url}/status`)
      .flush({ title: 'Records are unavailable.' }, { status: 503, statusText: 'Unavailable' });
    await fixture.whenStable();

    expect(text(page.querySelector<HTMLElement>('.page-header .tag')!)).toBe('New');
    expect(button(page, 'Reject').disabled).toBe(false);
    expect(document.body.textContent).toContain('Records are unavailable.');
  });

  it('deletes only after confirmation, then returns to the directory', async () => {
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    http.expectOne(url).flush(candidate);
    await fixture.whenStable();
    const answer = async (label: string) => {
      button(page, 'Delete').click();
      await fixture.whenStable();
      const dialog = document.querySelector<HTMLElement>('mat-dialog-container')!;
      expect(text(dialog)).toContain('John Doe (CAND-0001) will be deleted');
      button(dialog, label).click();
      await vi.waitFor(() => expect(document.querySelector('mat-dialog-container')).toBeNull());
      await fixture.whenStable();
    };

    await answer('Cancel');
    http.expectNone({ method: 'DELETE', url });
    expect(button(page, 'Delete').disabled).toBe(false);

    await answer('Delete candidate');
    http
      .expectOne({ method: 'DELETE', url })
      .flush(null, { status: 204, statusText: 'No Content' });
    expect(navigate).toHaveBeenCalledWith(['/candidates']);
  });

  it('explains when there is no such candidate', async () => {
    http.expectOne(url).flush({ title: 'Not Found' }, { status: 404, statusText: 'Not Found' });
    await fixture.whenStable();

    expect(text(page)).toContain('There is no candidate with the ID CAND-0001.');
  });
});

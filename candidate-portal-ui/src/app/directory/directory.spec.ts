import { HttpRequest } from '@angular/common/http';
import { HttpTestingController, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { environment } from '../../environments/environment';
import { button, listItems, testProviders, text } from '../testing';
import { IdCard } from '../shared/id-card';
import { Directory } from './directory';

const url = `${environment.apiUrl}/candidates`;

describe('Directory', () => {
  let fixture: ComponentFixture<Directory>;
  let page: HTMLElement;
  let http: HttpTestingController;

  beforeEach(async () => {
    TestBed.configureTestingModule({ imports: [Directory], providers: testProviders });
    fixture = TestBed.createComponent(Directory);
    page = fixture.nativeElement;
    http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
    http.expectOne(`${url}/statistics`).flush({
      totalCandidates: 30,
      currentlyEmployed: 12,
      unemployed: 10,
      availableImmediately: 4,
    });
  });

  afterEach(() => http.verify());

  const isList = (request: HttpRequest<unknown>) => request.url === url;

  function expectList(params: Record<string, string>): TestRequest {
    const request = http.expectOne(isList);
    for (const [name, value] of Object.entries(params)) {
      expect(request.request.params.get(name)).toBe(value);
    }
    return request;
  }

  async function respond(request: TestRequest, count: number, totalCount = count): Promise<void> {
    request.flush({ items: listItems(count), totalCount, page: 1, pageSize: 10 });
    await fixture.whenStable();
  }

  it('loads the newest candidates and shows the totals', async () => {
    await respond(
      expectList({ page: '1', pageSize: '10', sortBy: 'registeredAt', sortDirection: 'desc' }),
      10,
      30,
    );

    expect(page.querySelectorAll('tr.mat-mdc-row').length).toBe(10);
    expect(text(page)).toContain('30 registered, 12 currently employed');
    expect(text(page)).toContain('1 – 10 of 30');
    expect(page.querySelector('td a')!.getAttribute('href')).toBe('/candidates/CAND-0001');
  });

  it('searches once typing stops, from the first page', async () => {
    await respond(expectList({}), 10, 30);
    const input = page.querySelector('input')!;
    for (const value of ['j', 'jo', 'john ']) {
      input.value = value;
      input.dispatchEvent(new Event('input'));
    }
    await vi.waitFor(() => expect(fixture.componentInstance['query']().search).toBe('john'));
    await fixture.whenStable();

    await respond(expectList({ search: 'john', page: '1' }), 0);
    expect(text(page)).toContain('No candidates match your search.');
  });

  it('moves between pages and changes the page size', async () => {
    await respond(expectList({}), 10, 30);

    page.querySelector<HTMLButtonElement>('.mat-mdc-paginator-navigation-next')!.click();
    await fixture.whenStable();
    await respond(expectList({ page: '2' }), 10, 30);
    expect(text(page)).toContain('11 – 20 of 30');

    fixture.componentInstance['changePage']({ pageIndex: 0, pageSize: 50, length: 30 });
    await fixture.whenStable();
    await respond(expectList({ page: '1', pageSize: '50' }), 30);
    expect(page.querySelectorAll('tr.mat-mdc-row').length).toBe(30);
  });

  it('sorts by the chosen column', async () => {
    await respond(expectList({}), 3);

    page.querySelector<HTMLElement>('th.mat-column-lastName .mat-sort-header-container')!.click();
    await fixture.whenStable();

    await respond(expectList({ sortBy: 'lastName', sortDirection: 'asc' }), 3);
  });

  it('shows an empty message when nobody has registered', async () => {
    await respond(expectList({}), 0);
    expect(text(page)).toContain('No candidates have registered yet.');
  });

  it('offers another try when loading fails', async () => {
    expectList({}).flush(
      { title: 'Records are unavailable.' },
      { status: 503, statusText: 'Unavailable' },
    );
    await fixture.whenStable();
    expect(text(page)).toContain('Records are unavailable.');

    button(page, 'Try again').click();
    await fixture.whenStable();
    await respond(expectList({}), 2);
    expect(page.querySelectorAll('tr.mat-mdc-row').length).toBe(2);
  });

  async function choose(row: number, action: string): Promise<void> {
    page.querySelectorAll<HTMLElement>('td.mat-column-actions button')[row].click();
    await fixture.whenStable();
    button(document.querySelector<HTMLElement>('.mat-mdc-menu-panel')!, action).click();
    await fixture.whenStable();
  }

  it('filters by status, from the first page', async () => {
    await respond(expectList({ status: '' }), 10, 30);
    fixture.componentInstance['changePage']({ pageIndex: 1, pageSize: 10, length: 30 });
    await fixture.whenStable();
    await respond(expectList({ page: '2' }), 10, 30);

    fixture.componentInstance['filter']({ status: 'Shortlisted' });
    await fixture.whenStable();
    await respond(expectList({ status: 'Shortlisted', page: '1' }), 0);
    expect(text(page)).toContain('No candidates match these filters.');
  });

  it('shows and filters by sponsorship', async () => {
    const [needed, notNeeded, notAsked] = listItems(3);
    expectList({ sponsorshipRequired: '' }).flush({
      items: [
        { ...needed, sponsorshipRequired: true },
        { ...notNeeded, sponsorshipRequired: false },
        { ...notAsked, sponsorshipRequired: null },
      ],
      totalCount: 3,
      page: 1,
      pageSize: 10,
    });
    await fixture.whenStable();
    const cells = page.querySelectorAll<HTMLElement>('td.mat-column-sponsorshipRequired');
    expect(Array.from(cells).map(text)).toEqual(['Required', 'Not required', '—']);

    fixture.componentInstance['filter']({ sponsorshipRequired: false });
    await fixture.whenStable();
    await respond(expectList({ sponsorshipRequired: 'false', page: '1' }), 1);
  });

  it('rejects a candidate from the row menu and reloads the list', async () => {
    await respond(expectList({}), 3);

    await choose(1, 'Reject');
    const request = http.expectOne({ method: 'PUT', url: `${url}/CAND-0002/status` });
    expect(request.request.body).toEqual({ status: 'Rejected' });
    request.flush({});
    await fixture.whenStable();

    await respond(expectList({ page: '1' }), 3);
  });

  it('downloads the ID card from the row menu', async () => {
    await respond(expectList({}), 3);
    const download = vi.spyOn(TestBed.inject(IdCard), 'download').mockResolvedValue();

    await choose(2, 'Download ID card');

    expect(download).toHaveBeenCalledExactlyOnceWith(
      expect.objectContaining({ id: 'CAND-0003', status: 'New' }),
    );
  });

  it('goes back a page after deleting the last row on it, and updates the totals', async () => {
    await respond(expectList({}), 10, 11);
    fixture.componentInstance['changePage']({ pageIndex: 1, pageSize: 10, length: 11 });
    await fixture.whenStable();
    await respond(expectList({ page: '2' }), 1, 11);

    await choose(0, 'Delete');
    button(
      document.querySelector<HTMLElement>('mat-dialog-container')!,
      'Delete candidate',
    ).click();
    await vi.waitFor(() =>
      http.expectOne({ method: 'DELETE', url: `${url}/CAND-0001` }).flush(null),
    );
    await fixture.whenStable();

    http.expectOne(`${url}/statistics`).flush({
      totalCandidates: 10,
      currentlyEmployed: 5,
      unemployed: 5,
      availableImmediately: 1,
    });
    await respond(expectList({ page: '1' }), 10, 10);
    expect(text(page)).toContain('10 registered, 5 currently employed');
  });
});

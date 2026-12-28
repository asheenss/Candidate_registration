import { HttpTestingController, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { environment } from '../../environments/environment';
import { ActivityEntry } from '../core/activity.service';
import { button, testProviders, text } from '../testing';
import { Activity } from './activity';

describe('Activity log', () => {
  let fixture: ComponentFixture<Activity>;
  let page: HTMLElement;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [Activity], providers: testProviders });
    fixture = TestBed.createComponent(Activity);
    page = fixture.nativeElement;
    http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
  });

  afterEach(() => http.verify());

  function expectList(params: Record<string, string>): TestRequest {
    const request = http.expectOne(({ url }) => url === `${environment.apiUrl}/activity`);
    for (const [name, value] of Object.entries(params)) {
      expect(request.request.params.get(name), name).toBe(value);
    }
    return request;
  }

  const entry: ActivityEntry = {
    time: '2026-12-28T10:00:00Z',
    actor: 'Administrator',
    action: 'Changed status',
    candidateId: 'CAND-0001',
    candidateName: 'John Doe',
    details: 'New to Shortlisted',
  };

  async function respond(request: TestRequest, items: ActivityEntry[], totalCount = items.length) {
    request.flush({ items, totalCount, page: 1, pageSize: 25 });
    await fixture.whenStable();
  }

  const rows = () => Array.from(page.querySelectorAll<HTMLElement>('tr.mat-mdc-row'));

  it('shows who did what, and links to candidates that still exist', async () => {
    await respond(expectList({ actor: '', action: '', page: '1', pageSize: '25' }), [
      entry,
      { ...entry, action: 'Deleted candidate', candidateName: null, details: null },
      {
        ...entry,
        actor: 'Visitor',
        action: 'Sign-in failed',
        candidateId: null,
        candidateName: null,
      },
    ]);

    const [changed, deleted, failed] = rows();
    expect(text(changed)).toMatch(
      /28 Dec 2026, \d\d:00:00 ?Administrator ?Changed status ?John Doe CAND-0001 ?New to Shortlisted/,
    );
    expect(changed.querySelector('a')!.getAttribute('href')).toBe('/candidates/CAND-0001');
    expect(text(deleted)).toContain('Deleted CAND-0001');
    expect(deleted.querySelector('a')).toBeNull();
    expect(text(failed)).toContain('Visitor');
    expect(failed.querySelector('a')).toBeNull();
  });

  it('filters from the first page, and keeps the filter when paging', async () => {
    await respond(expectList({}), [entry], 60);
    page.querySelector<HTMLButtonElement>('.mat-mdc-paginator-navigation-next')!.click();
    await vi.waitFor(() => expect(fixture.componentInstance['query']().page).toBe(2));
    fixture.detectChanges();
    const second = expectList({ page: '2' });
    expect(rows().length).toBe(1); // The previous entries stay while the next ones load.
    await respond(second, [entry], 60);

    fixture.componentInstance['update']({ action: 'Changed status' });
    fixture.detectChanges();
    await respond(expectList({ action: 'Changed status', page: '1' }), [], 0);
    expect(text(page)).toContain('Nothing in the log matches these filters.');
  });

  it('explains a failure and can try again', async () => {
    expectList({}).flush(
      { title: 'Records are temporarily unavailable.' },
      { status: 503, statusText: 'Unavailable' },
    );
    await fixture.whenStable();
    expect(text(page.querySelector<HTMLElement>('[role=alert]')!)).toContain(
      'Records are temporarily unavailable.',
    );

    button(page, 'Try again').click();
    fixture.detectChanges();
    await respond(expectList({}), []);
    expect(text(page)).toContain('Nothing has been logged yet.');
  });
});

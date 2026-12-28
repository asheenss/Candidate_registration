import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '../../environments/environment';
import { listItems, testProviders, text } from '../testing';
import { Dashboard } from './dashboard';

describe('Dashboard', () => {
  it('shows the four totals and the latest registrations', async () => {
    TestBed.configureTestingModule({ imports: [Dashboard], providers: testProviders });
    const fixture = TestBed.createComponent(Dashboard);
    const http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();

    const url = `${environment.apiUrl}/candidates`;
    http.expectOne(`${url}/statistics`).flush({
      totalCandidates: 1200,
      currentlyEmployed: 700,
      unemployed: 300,
      availableImmediately: 45,
    });
    http
      .expectOne((request) => request.url === url)
      .flush({ items: listItems(5), totalCount: 1200, page: 1, pageSize: 5 });
    await fixture.whenStable();

    const cards = Array.from(
      fixture.nativeElement.querySelectorAll('.total') as NodeListOf<HTMLElement>,
    );
    expect(
      cards.map((card) => [
        text(card.querySelector<HTMLElement>('.label')!),
        text(card.querySelector<HTMLElement>('.value')!),
      ]),
    ).toEqual([
      ['Total Candidates', '1,200'],
      ['Currently Employed', '700'],
      ['Unemployed', '300'],
      ['Immediate Joiners', '45'],
    ]);
    expect(fixture.nativeElement.querySelectorAll('.row').length).toBe(5);
  });
});

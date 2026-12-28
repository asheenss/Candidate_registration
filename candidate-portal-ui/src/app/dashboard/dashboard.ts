import { DatePipe, DecimalPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { RouterLink } from '@angular/router';
import { forkJoin } from 'rxjs';
import { errorMessage } from '../core/api-error';
import { CandidateService } from '../core/candidate.service';
import { initials } from '../shared/candidate-card';

@Component({
  selector: 'app-dashboard',
  imports: [
    DatePipe,
    DecimalPipe,
    MatButtonModule,
    MatIconModule,
    MatProgressBarModule,
    RouterLink,
  ],
  templateUrl: './dashboard.html',
  styleUrl: './dashboard.scss',
})
export class Dashboard {
  private readonly service = inject(CandidateService);
  protected readonly initials = initials;

  protected readonly result = rxResource({
    stream: () =>
      forkJoin({
        statistics: this.service.statistics(),
        latest: this.service.list({
          search: '',
          status: '',
          sponsorshipRequired: '',
          sortBy: 'registeredAt',
          sortDirection: 'desc',
          page: 1,
          pageSize: 5,
        }),
      }),
  });

  protected readonly cards = computed(() => {
    const totals = this.result.hasValue() ? this.result.value().statistics : null;
    if (!totals) return [];

    const share = (count: number) =>
      totals.totalCandidates
        ? `${Math.round((count / totals.totalCandidates) * 100)}% of candidates`
        : '';
    return [
      { label: 'Total Candidates', value: totals.totalCandidates, note: 'Registered so far' },
      {
        label: 'Currently Employed',
        value: totals.currentlyEmployed,
        note: share(totals.currentlyEmployed),
      },
      { label: 'Unemployed', value: totals.unemployed, note: share(totals.unemployed) },
      {
        label: 'Immediate Joiners',
        value: totals.availableImmediately,
        note: 'Can start without notice',
      },
    ];
  });

  protected readonly latest = computed(() =>
    this.result.hasValue() ? this.result.value().latest.items : [],
  );

  protected readonly error = computed(() => {
    const error = this.result.error();
    return error ? errorMessage(error instanceof HttpErrorResponse ? error : error.cause) : '';
  });
}

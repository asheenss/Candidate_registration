import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable, toSignal } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatMenuModule } from '@angular/material/menu';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatSortModule, Sort } from '@angular/material/sort';
import { MatTableModule } from '@angular/material/table';
import { RouterLink } from '@angular/router';
import {
  BehaviorSubject,
  catchError,
  debounceTime,
  distinctUntilChanged,
  finalize,
  map,
  of,
  switchMap,
  tap,
} from 'rxjs';
import { errorMessage } from '../core/api-error';
import { CANDIDATE_STATUSES } from '../core/candidate-options';
import { CandidateListItem, CandidateQuery, CandidateStatus } from '../core/candidate.models';
import { CandidateService } from '../core/candidate.service';
import { toIsoDate } from '../core/dates';
import { saveFile } from '../core/save-file';
import { CandidateReview, DECISIONS } from '../shared/candidate-review';
import { IdCard } from '../shared/id-card';

@Component({
  selector: 'app-directory',
  imports: [
    DatePipe,
    DecimalPipe,
    MatButtonModule,
    MatIconModule,
    MatInputModule,
    MatMenuModule,
    MatPaginatorModule,
    MatProgressBarModule,
    MatSelectModule,
    MatSortModule,
    MatTableModule,
    ReactiveFormsModule,
    RouterLink,
  ],
  templateUrl: './directory.html',
  styleUrls: ['../shared/list-page.scss', './directory.scss'],
})
export class Directory {
  private readonly service = inject(CandidateService);
  private readonly review = inject(CandidateReview);
  private readonly snackBar = inject(MatSnackBar);

  protected readonly idCard = inject(IdCard);
  protected readonly statuses = CANDIDATE_STATUSES;
  protected readonly decisions = DECISIONS;

  /** Column names double as the API's sort keys. */
  protected readonly columns = [
    'id',
    'firstName',
    'lastName',
    'status',
    'sponsorshipRequired',
    'email',
    'mobileNumber',
    'currentJobTitle',
    'currentCompany',
    'totalExperience',
    'expectedSalary',
    'noticePeriod',
    'currentLocation',
    'registeredAt',
    'actions',
  ];

  protected readonly search = new FormControl('', { nonNullable: true });
  protected readonly query = signal<CandidateQuery>({
    search: '',
    status: '',
    sponsorshipRequired: '',
    sortBy: 'registeredAt',
    sortDirection: 'desc',
    page: 1,
    pageSize: 10,
  });

  protected readonly rows = signal<CandidateListItem[]>([]);
  protected readonly totalCount = signal(0);
  protected readonly loading = signal(true);
  protected readonly error = signal('');
  protected readonly exporting = signal(false);

  protected readonly emptyMessage = computed(() => {
    const { search, status, sponsorshipRequired } = this.query();
    const filtered = status !== '' || sponsorshipRequired !== '';
    if (search && filtered) return 'No candidates match your search and filters.';
    if (search) return 'No candidates match your search. Check the spelling or try fewer letters.';
    if (filtered) return 'No candidates match these filters.';
    return 'No candidates have registered yet. New registrations appear here.';
  });

  private readonly totalsChanged = new BehaviorSubject<void>(undefined);

  /** Null while loading, or if the totals are not available; the list works without them. */
  protected readonly statistics = toSignal(
    this.totalsChanged.pipe(
      switchMap(() => this.service.statistics().pipe(catchError(() => of(null)))),
    ),
    { initialValue: null },
  );

  constructor() {
    this.search.valueChanges
      .pipe(
        debounceTime(300),
        map((text) => text.trim()),
        distinctUntilChanged(),
        takeUntilDestroyed(),
      )
      .subscribe((search) => this.update({ search, page: 1 }));

    // switchMap drops the response to an older query, so results never appear out of order.
    toObservable(this.query)
      .pipe(
        tap(() => {
          this.loading.set(true);
          this.error.set('');
        }),
        switchMap((query) =>
          this.service.list(query).pipe(
            catchError((error: unknown) => {
              this.error.set(errorMessage(error));
              return of({ items: [], totalCount: 0 });
            }),
          ),
        ),
        takeUntilDestroyed(),
      )
      .subscribe((result) => {
        this.rows.set(result.items);
        this.totalCount.set(result.totalCount);
        this.loading.set(false);
      });
  }

  protected sort({ active, direction }: Sort): void {
    this.update(
      direction
        ? { sortBy: active, sortDirection: direction, page: 1 }
        : { sortBy: 'registeredAt', sortDirection: 'desc', page: 1 },
    );
  }

  protected changePage({ pageIndex, pageSize }: PageEvent): void {
    this.update({ page: pageIndex + 1, pageSize });
  }

  protected filter(changes: Partial<CandidateQuery>): void {
    this.update({ ...changes, page: 1 });
  }

  protected reload(): void {
    this.update({});
  }

  protected setStatus(candidate: CandidateListItem, status: CandidateStatus): void {
    this.review.setStatus(candidate, status).subscribe(() => this.reloadAfterChange());
  }

  protected delete(candidate: CandidateListItem): void {
    this.review.delete(candidate).subscribe(() => {
      this.totalsChanged.next();
      this.reloadAfterChange();
    });
  }

  protected export(): void {
    this.exporting.set(true);
    this.service
      .exportCsv()
      .pipe(finalize(() => this.exporting.set(false)))
      .subscribe({
        next: (file) => saveFile(file, `candidates-${toIsoDate(new Date())}.csv`),
        error: (error: unknown) =>
          this.snackBar.open(errorMessage(error), 'Close', { duration: 8000 }),
      });
  }

  /** The last row of a page can leave the list, by being deleted or by no longer matching the filter. */
  private reloadAfterChange(): void {
    const { page } = this.query();
    this.update({ page: this.rows().length === 1 && page > 1 ? page - 1 : page });
  }

  private update(changes: Partial<CandidateQuery>): void {
    this.query.update((query) => ({ ...query, ...changes }));
  }
}

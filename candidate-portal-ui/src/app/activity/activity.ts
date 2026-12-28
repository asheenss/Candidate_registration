import { DatePipe } from '@angular/common';
import { Component, computed, inject, linkedSignal, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatPaginatorModule } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatTableModule } from '@angular/material/table';
import { RouterLink } from '@angular/router';
import {
  ACTIVITY_ACTIONS,
  ACTIVITY_ACTORS,
  ActivityEntry,
  ActivityQuery,
  ActivityService,
} from '../core/activity.service';
import { errorMessage, originalError } from '../core/api-error';
import { PagedResult } from '../core/candidate.models';

type Entries = Pick<PagedResult<ActivityEntry>, 'items' | 'totalCount'>;

@Component({
  selector: 'app-activity',
  imports: [
    DatePipe,
    MatButtonModule,
    MatIconModule,
    MatPaginatorModule,
    MatProgressBarModule,
    MatSelectModule,
    MatTableModule,
    RouterLink,
  ],
  templateUrl: './activity.html',
  styleUrls: ['../shared/list-page.scss', './activity.scss'],
})
export class Activity {
  private readonly service = inject(ActivityService);

  protected readonly actors = ACTIVITY_ACTORS;
  protected readonly actions = ACTIVITY_ACTIONS;
  protected readonly columns = ['time', 'actor', 'action', 'candidate', 'details'];

  protected readonly query = signal<ActivityQuery>({
    actor: '',
    action: '',
    page: 1,
    pageSize: 25,
  });

  protected readonly result = rxResource({
    params: () => this.query(),
    stream: ({ params }) => this.service.list(params),
  });

  /** Keeps the previous entries on screen while the next ones load. */
  protected readonly entries = linkedSignal<Entries | null, Entries>({
    source: () => (this.result.hasValue() ? this.result.value() : null),
    computation: (loaded, previous) => loaded ?? previous?.value ?? { items: [], totalCount: 0 },
  });

  protected readonly error = computed(() => {
    const error = this.result.error();
    return error ? errorMessage(originalError(error)) : '';
  });

  /** Goes back to the first page, unless the change is about paging. */
  protected update(changes: Partial<ActivityQuery>): void {
    this.query.update((query) => ({ ...query, page: 1, ...changes }));
  }
}

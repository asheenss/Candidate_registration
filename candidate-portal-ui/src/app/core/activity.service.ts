import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../environments/environment';
import { PagedResult } from './candidate.models';

export const ACTIVITY_ACTORS = ['Administrator', 'Visitor'] as const;

/** Repeated from ActivityEntry.cs in the API. Change both together. */
export const ACTIVITY_ACTIONS = [
  'Signed in',
  'Sign-in failed',
  'Signed out',
  'Viewed details',
  'Changed status',
  'Downloaded resume',
  'Downloaded ID card',
  'Exported candidates',
  'Deleted candidate',
  'Registered',
  'Registration refused',
] as const;

export interface ActivityEntry {
  time: string;
  actor: string;
  action: string;
  candidateId: string | null;
  /** Null when the candidate has been deleted. */
  candidateName: string | null;
  details: string | null;
}

export interface ActivityQuery {
  /** Empty for everyone. */
  actor: string;
  /** Empty for all actions. */
  action: string;
  /** 1-based. */
  page: number;
  pageSize: number;
}

@Injectable({ providedIn: 'root' })
export class ActivityService {
  private readonly http = inject(HttpClient);

  list(query: ActivityQuery): Observable<PagedResult<ActivityEntry>> {
    return this.http.get<PagedResult<ActivityEntry>>(`${environment.apiUrl}/activity`, {
      params: new HttpParams({ fromObject: { ...query } }),
    });
  }
}

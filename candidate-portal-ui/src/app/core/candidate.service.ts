import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../environments/environment';
import {
  Candidate,
  CandidateListItem,
  CandidateQuery,
  CandidateRegistration,
  CandidateStatistics,
  CandidateStatus,
  PagedResult,
} from './candidate.models';
import { toIsoDate } from './dates';

@Injectable({ providedIn: 'root' })
export class CandidateService {
  private readonly http = inject(HttpClient);
  private readonly url = `${environment.apiUrl}/candidates`;

  register(
    values: CandidateRegistration,
    resume: File | null,
    photo: Blob | null,
  ): Observable<Candidate> {
    const form = new FormData();
    for (const [field, value] of Object.entries(values)) {
      if (Array.isArray(value)) {
        value.forEach((item) => form.append(field, item));
      } else if (value instanceof Date) {
        form.append(field, toIsoDate(value));
      } else if (value !== null && value !== '') {
        form.append(field, String(value));
      }
    }
    if (resume) {
      form.append('resume', resume, resume.name);
    }
    if (photo) {
      form.append('photo', photo, 'photo.jpg');
    }
    return this.http.post<Candidate>(this.url, form);
  }

  list(query: CandidateQuery): Observable<PagedResult<CandidateListItem>> {
    return this.http.get<PagedResult<CandidateListItem>>(this.url, {
      params: new HttpParams({ fromObject: { ...query } }),
    });
  }

  get(id: string): Observable<Candidate> {
    return this.http.get<Candidate>(`${this.url}/${encodeURIComponent(id)}`);
  }

  setStatus(id: string, status: CandidateStatus): Observable<Candidate> {
    return this.http.put<Candidate>(`${this.url}/${encodeURIComponent(id)}/status`, { status });
  }

  delete(id: string): Observable<void> {
    return this.http.delete<void>(`${this.url}/${encodeURIComponent(id)}`);
  }

  statistics(): Observable<CandidateStatistics> {
    return this.http.get<CandidateStatistics>(`${this.url}/statistics`);
  }

  exportCsv(): Observable<Blob> {
    return this.http.get(`${this.url}/export`, { responseType: 'blob' });
  }

  resume(id: string): Observable<Blob> {
    return this.http.get(`${this.url}/${encodeURIComponent(id)}/resume`, { responseType: 'blob' });
  }

  /** Notes the download in the activity log. The card itself is made in the browser. */
  recordIdCardDownload(id: string): Observable<void> {
    return this.http.post<void>(`${this.url}/${encodeURIComponent(id)}/id-card-downloads`, null);
  }

  photo(id: string): Observable<Blob> {
    return this.http.get(`${this.url}/${encodeURIComponent(id)}/photo`, { responseType: 'blob' });
  }
}

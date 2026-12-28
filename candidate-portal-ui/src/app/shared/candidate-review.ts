import { HttpErrorResponse } from '@angular/common/http';
import { Component, Injectable, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialog, MatDialogModule } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { EMPTY, Observable, catchError, filter, switchMap, tap } from 'rxjs';
import { errorMessage } from '../core/api-error';
import { Candidate, CandidateStatus } from '../core/candidate.models';
import { CandidateService } from '../core/candidate.service';

type Reviewed = Pick<Candidate, 'id' | 'firstName' | 'lastName'>;

/** The decisions, in the order they are offered. */
export const DECISIONS: { status: CandidateStatus; label: string; icon: string }[] = [
  { status: 'Shortlisted', label: 'Shortlist', icon: 'playlist_add_check' },
  { status: 'Selected', label: 'Select', icon: 'how_to_reg' },
  { status: 'Rejected', label: 'Reject', icon: 'person_off' },
  { status: 'New', label: 'Move back to New', icon: 'undo' },
];

const OUTCOMES: Record<CandidateStatus, string> = {
  Shortlisted: 'was shortlisted',
  Selected: 'was selected',
  Rejected: 'was rejected',
  New: 'was moved back to New',
};

@Component({
  imports: [MatButtonModule, MatDialogModule],
  template: `
    <h2 mat-dialog-title>Delete this candidate?</h2>
    <mat-dialog-content>
      <p>
        <strong dir="auto">{{ candidate.firstName }} {{ candidate.lastName }}</strong> ({{
          candidate.id
        }}) will be deleted, with all details and any resume. This cannot be undone.
      </p>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button type="button" mat-dialog-close>Cancel</button>
      <button mat-flat-button type="button" class="danger" [mat-dialog-close]="true">
        Delete candidate
      </button>
    </mat-dialog-actions>
  `,
})
class ConfirmDelete {
  protected readonly candidate = inject<Reviewed>(MAT_DIALOG_DATA);
}

/**
 * An administrator's decisions about a candidate. Each one tells the administrator how it went, and emits only when
 * it succeeded.
 */
@Injectable({ providedIn: 'root' })
export class CandidateReview {
  private readonly service = inject(CandidateService);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);

  setStatus(candidate: Reviewed, status: CandidateStatus): Observable<Candidate> {
    return this.service.setStatus(candidate.id, status).pipe(
      tap(() => this.notify(`${fullName(candidate)} ${OUTCOMES[status]}.`)),
      catchError((error: unknown) => this.explain(error)),
    );
  }

  /** Asks for confirmation first. */
  delete(candidate: Reviewed): Observable<void> {
    return this.dialog
      .open<ConfirmDelete, Reviewed, boolean>(ConfirmDelete, { data: candidate, maxWidth: 480 })
      .afterClosed()
      .pipe(
        filter((confirmed) => confirmed === true),
        switchMap(() => this.service.delete(candidate.id)),
        tap(() => this.notify(`${fullName(candidate)} was deleted.`)),
        catchError((error: unknown) => this.explain(error)),
      );
  }

  private explain(error: unknown): Observable<never> {
    const missing = error instanceof HttpErrorResponse && error.status === 404;
    this.notify(missing ? 'This candidate has already been deleted.' : errorMessage(error));
    return EMPTY;
  }

  private notify(message: string): void {
    this.snackBar.open(message, 'Close', { duration: 8000 });
  }
}

const fullName = ({ firstName, lastName }: Reviewed) => `${firstName} ${lastName}`;

import { DatePipe, DecimalPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject, input, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSnackBar } from '@angular/material/snack-bar';
import { Router, RouterLink } from '@angular/router';
import { finalize, switchMap } from 'rxjs';
import { errorMessage, originalError } from '../core/api-error';
import { Candidate, CandidateStatus } from '../core/candidate.models';
import { CandidateService } from '../core/candidate.service';
import { toDataUrl } from '../core/photo';
import { saveFile } from '../core/save-file';
import { CandidateCard } from '../shared/candidate-card';
import { CandidateReview, DECISIONS } from '../shared/candidate-review';
import { IdCard } from '../shared/id-card';

@Component({
  selector: 'app-details',
  imports: [
    CandidateCard,
    DatePipe,
    DecimalPipe,
    MatButtonModule,
    MatIconModule,
    MatProgressBarModule,
    RouterLink,
  ],
  templateUrl: './details.html',
  styleUrl: './details.scss',
})
export class Details {
  private readonly service = inject(CandidateService);
  private readonly review = inject(CandidateReview);
  private readonly router = inject(Router);
  private readonly snackBar = inject(MatSnackBar);

  protected readonly idCard = inject(IdCard);
  protected readonly decisions = DECISIONS;
  /** The decision that usually follows, shown as the main button. */
  protected readonly nextStep: Partial<Record<CandidateStatus, CandidateStatus>> = {
    New: 'Shortlisted',
    Shortlisted: 'Selected',
  };

  /** From the route. */
  readonly id = input.required<string>();

  protected readonly result = rxResource({
    params: () => this.id(),
    stream: ({ params: id }) => this.service.get(id),
  });

  protected readonly candidate = computed(() =>
    this.result.hasValue() ? this.result.value() : null,
  );

  private readonly photoResult = rxResource({
    // Undefined, which means there is nothing to load, until a candidate with a photo is shown.
    params: () => (this.candidate()?.hasPhoto ? this.candidate()?.id : undefined),
    stream: ({ params: id }) => this.service.photo(id).pipe(switchMap(toDataUrl)),
  });

  /** Empty while loading, and when it is not available. The card shows the initials then. */
  protected readonly photo = computed(() =>
    this.photoResult.hasValue() ? this.photoResult.value() : '',
  );

  protected readonly error = computed(() => {
    const original = originalError(this.result.error());
    if (!original) return '';
    return original instanceof HttpErrorResponse && original.status === 404
      ? `There is no candidate with the ID ${this.id()}.`
      : errorMessage(original);
  });

  protected readonly downloading = signal(false);
  protected readonly saving = signal(false);

  protected setStatus(candidate: Candidate, status: CandidateStatus): void {
    this.saving.set(true);
    this.review
      .setStatus(candidate, status)
      .pipe(finalize(() => this.saving.set(false)))
      .subscribe((updated) => {
        // Another candidate may have been opened in the meantime.
        if (updated.id === this.candidate()?.id) this.result.set(updated);
      });
  }

  protected delete(candidate: Candidate): void {
    this.saving.set(true);
    this.review
      .delete(candidate)
      .pipe(finalize(() => this.saving.set(false)))
      .subscribe(() => this.router.navigate(['/candidates']));
  }

  protected downloadResume(candidate: Candidate): void {
    this.downloading.set(true);
    this.service
      .resume(candidate.id)
      .pipe(finalize(() => this.downloading.set(false)))
      .subscribe({
        next: (file) => saveFile(file, candidate.resumeFileName ?? `${candidate.id}-resume`),
        error: (error: unknown) => {
          const missing = error instanceof HttpErrorResponse && error.status === 404;
          this.snackBar.open(
            missing ? 'The resume file is no longer available.' : errorMessage(error),
            'Close',
            { duration: 8000 },
          );
        },
      });
  }
}

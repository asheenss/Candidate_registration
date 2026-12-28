import { Component, computed, input } from '@angular/core';
import { CandidateStatus } from '../core/candidate.models';

/** What the card shows. Missing values appear as placeholders. */
export interface CardDetails {
  id?: string | null;
  firstName?: string | null;
  lastName?: string | null;
  currentJobTitle?: string | null;
  currentCompany?: string | null;
  currentLocation?: string | null;
  totalExperience?: number | null;
  noticePeriod?: string | null;
}

/** The badge that a candidate fills in while registering, and that recruiters see on the candidate's record. */
@Component({
  selector: 'app-candidate-card',
  template: `
    <div class="card" [class.issued]="details().id">
      <span class="slot"></span>
      @if (badge() === 'New') {
        <span class="new">New</span>
      }
      <div class="picture">
        @if (photo(); as address) {
          <img class="photo" [src]="address" alt="" />
        } @else {
          <span class="initials" [class.empty]="!initials()">{{ initials() }}</span>
        }
        @if (badge(); as status) {
          @if (status !== 'New') {
            <span [class]="'badge ' + status.toLowerCase()">{{ status }}</span>
          }
        }
      </div>
      <p class="name" dir="auto" [class.empty]="!name()">{{ name() || 'Your name' }}</p>
      <p class="job" [class.empty]="!details().currentJobTitle">
        {{ details().currentJobTitle || 'Job title' }}
      </p>
      <p class="job" [class.empty]="!details().currentCompany">
        {{ details().currentCompany || 'Company' }}
      </p>
      <dl>
        @for (fact of facts(); track fact.label) {
          <div>
            <dt>{{ fact.label }}</dt>
            <dd>{{ fact.value || '–' }}</dd>
          </div>
        }
      </dl>
      <p class="strip">
        @if (details().id; as id) {
          <span class="candidate-id">{{ id }}</span>
        } @else {
          Your ID is printed here when you register
        }
      </p>
    </div>
  `,
  styleUrl: './candidate-card.scss',
})
export class CandidateCard {
  readonly details = input.required<CardDetails>();
  /** The address of a photo to show instead of the initials. */
  readonly photo = input('');
  /** The administrator's decision, shown across the photo, or in the corner while it is New. Leave out where candidates can see the card. */
  readonly badge = input<CandidateStatus>();

  protected readonly name = computed(() =>
    [this.details().firstName, this.details().lastName]
      .map((part) => part?.trim())
      .filter(Boolean)
      .join(' '),
  );
  protected readonly initials = computed(() => initials(this.details()));
  protected readonly facts = computed(() => cardFacts(this.details()));
}

/** The lines under the name. */
export function cardFacts({ currentLocation, totalExperience, noticePeriod }: CardDetails) {
  return [
    { label: 'Location', value: currentLocation },
    { label: 'Experience', value: totalExperience == null ? null : `${totalExperience} years` },
    { label: 'Notice period', value: noticePeriod },
  ];
}

/** Up to two letters. Array.from keeps characters outside the basic range, such as emoji, whole. */
export function initials(person: { firstName?: string | null; lastName?: string | null }): string {
  return [person.firstName, person.lastName]
    .map((part) => Array.from(part?.trim() ?? '')[0] ?? '')
    .join('')
    .toUpperCase();
}

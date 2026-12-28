import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { routes } from './app.routes';
import { authInterceptor } from './core/auth.interceptor';
import { Candidate, CandidateListItem } from './core/candidate.models';

/** The app's real providers, with a fake HTTP backend. */
export const testProviders = [
  provideRouter(routes, withComponentInputBinding()),
  provideHttpClient(withInterceptors([authInterceptor])),
  provideHttpClientTesting(),
];

export const candidate: Candidate = {
  id: 'CAND-0001',
  firstName: 'John',
  lastName: 'Doe',
  dateOfBirth: '1990-05-10',
  gender: 'Male',
  nationality: null,
  mobileNumber: '+971501234567',
  email: 'john@example.com',
  currentLocation: 'Abu Dhabi',
  address: null,
  currentJobTitle: 'Software Developer',
  currentCompany: 'ABC Technologies',
  totalExperience: 8,
  relevantExperience: 5,
  currentSalary: null,
  expectedSalary: 25000,
  noticePeriod: '30 Days',
  employmentStatus: 'Currently Employed',
  visaStatus: 'Golden Visa',
  sponsorshipRequired: null,
  preferredJobLocations: ['Dubai', 'Remote'],
  highestQualification: null,
  technicalSkills: 'C#, Angular',
  certifications: null,
  linkedInProfile: 'https://linkedin.com/in/john',
  gitHubProfile: null,
  additionalComments: null,
  resumeFileName: 'john-cv.pdf',
  hasPhoto: false,
  registeredAt: '2026-12-25T08:30:00Z',
  status: 'New',
};

export function listItems(count: number): CandidateListItem[] {
  return Array.from({ length: count }, (_, i) => ({
    ...candidate,
    id: `CAND-${String(i + 1).padStart(4, '0')}`,
    firstName: `Name${i + 1}`,
  }));
}

export function text(element: HTMLElement): string {
  return (element.textContent ?? '').replace(/\s+/g, ' ').trim();
}

export function button(element: HTMLElement, label: string): HTMLButtonElement {
  const found = Array.from(element.querySelectorAll('button')).find((b) => text(b).includes(label));
  if (!found) throw new Error(`No button labelled "${label}"`);
  return found;
}

import { CANDIDATE_STATUSES } from './candidate-options';

export type CandidateStatus = (typeof CANDIDATE_STATUSES)[number];

export interface Candidate {
  id: string;
  firstName: string;
  lastName: string;
  /** yyyy-MM-dd */
  dateOfBirth: string;
  gender: string | null;
  nationality: string | null;
  mobileNumber: string;
  email: string;
  currentLocation: string;
  address: string | null;
  currentJobTitle: string;
  currentCompany: string;
  totalExperience: number;
  relevantExperience: number | null;
  currentSalary: number | null;
  expectedSalary: number | null;
  noticePeriod: string;
  employmentStatus: string;
  visaStatus: string | null;
  /** Null for registrations from before this was asked. */
  sponsorshipRequired: boolean | null;
  preferredJobLocations: string[];
  highestQualification: string | null;
  technicalSkills: string | null;
  certifications: string | null;
  linkedInProfile: string | null;
  gitHubProfile: string | null;
  additionalComments: string | null;
  resumeFileName: string | null;
  hasPhoto: boolean;
  registeredAt: string;
  status: CandidateStatus;
}

export type CandidateListItem = Pick<
  Candidate,
  | 'id'
  | 'firstName'
  | 'lastName'
  | 'email'
  | 'mobileNumber'
  | 'currentJobTitle'
  | 'currentCompany'
  | 'totalExperience'
  | 'expectedSalary'
  | 'noticePeriod'
  | 'currentLocation'
  | 'registeredAt'
  | 'status'
  | 'sponsorshipRequired'
  | 'hasPhoto'
>;

export interface CandidateQuery {
  search: string;
  /** Empty for all candidates. */
  status: CandidateStatus | '';
  /** Empty for all candidates. */
  sponsorshipRequired: boolean | '';
  sortBy: string;
  sortDirection: 'asc' | 'desc';
  /** 1-based. */
  page: number;
  pageSize: number;
}

export interface PagedResult<T> {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
}

export interface CandidateStatistics {
  totalCandidates: number;
  currentlyEmployed: number;
  unemployed: number;
  availableImmediately: number;
}

/** Values collected by the registration form. */
export interface CandidateRegistration {
  [field: string]: string | number | boolean | Date | string[] | null;
}

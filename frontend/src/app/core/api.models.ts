// Hand-written to mirror the API's OpenAPI document (/openapi/v1.json) and docs/api-contract.md.
// If the API changes shape, update these by hand.

export type Role = 'Claimant' | 'Officer' | 'Manager';
export type Market = 'SG' | 'MY' | 'HK' | 'TH' | 'ID' | 'PH';
export type ClaimType = 'Motor' | 'Property';
export type ClaimStatus =
  | 'Submitted'
  | 'UnderReview'
  | 'AwaitingInformation'
  | 'Approved'
  | 'Settled'
  | 'Rejected';

export const MARKETS: Market[] = ['SG', 'MY', 'HK', 'TH', 'ID', 'PH'];
export const CLAIM_TYPES: ClaimType[] = ['Motor', 'Property'];
export const CLAIM_STATUSES: ClaimStatus[] = [
  'Submitted',
  'UnderReview',
  'AwaitingInformation',
  'Approved',
  'Settled',
  'Rejected',
];

export interface User {
  id: string;
  name: string;
  role: Role;
  market: Market;
}

export interface Policy {
  id: string;
  policyNumber: string;
  product: ClaimType;
  market: Market;
  currency: string;
  sumInsured: number;
  inceptionDate: string; // yyyy-MM-dd
  expiryDate: string; // yyyy-MM-dd
}

export interface SubmitClaimRequest {
  policyId: string;
  incidentDate: string; // yyyy-MM-dd
  incidentLocation: string;
  description: string;
  estimatedLoss: number;
}

export interface SubmitClaimResponse {
  id: string;
  claimNumber: string;
  status: ClaimStatus;
}

export interface Paged<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface ClaimListItem {
  id: string;
  claimNumber: string;
  status: ClaimStatus;
  type: ClaimType;
  market: Market;
  currency: string;
  incidentDate: string;
  estimatedLoss: number;
  submittedAt: string;
  claimantName: string;
  assignedOfficerName: string | null;
}

export interface InformationRequest {
  id: string;
  question: string;
  askedAt: string;
  response: string | null;
  respondedAt: string | null;
  status: 'Open' | 'Answered';
}

export interface HistoryEntry {
  type: string; // a ClaimEventTypes name, e.g. "ClaimApproved"
  occurredAt: string;
  detail: string;
  actorName: string;
}

export interface ClaimDetail {
  id: string;
  claimNumber: string;
  status: ClaimStatus;
  type: ClaimType;
  market: Market;
  currency: string;
  incidentDate: string;
  incidentLocation: string;
  description: string;
  estimatedLoss: number;
  /** Null for claimants: the reserve is the insurer's internal estimate. */
  reserveAmount?: number | null;
  approvedAmount: number | null;
  settledAmount: number | null;
  rejectionReason: string | null;
  submittedAt: string;
  updatedAt: string;
  version: number;
  policyId: string;
  policyNumber: string;
  product: ClaimType;
  sumInsured: number;
  claimantId: string;
  claimantName: string;
  assignedOfficerId: string | null;
  assignedOfficerName: string | null;
  informationRequests: InformationRequest[];
  history: HistoryEntry[];
}

export interface Notification {
  id: string;
  claimId: string;
  message: string;
  createdAt: string;
  read: boolean;
}

export interface OfficerWorkload {
  officerId: string;
  officerName: string;
  underReview: number;
  awaitingInformation: number;
  approved: number;
  openTotal: number;
  oldestOpenDays: number | null;
  settledLast30Days: number;
  rejectedLast30Days: number;
}

export interface Workload {
  unassigned: number;
  oldestUnassignedDays: number | null;
  officers: OfficerWorkload[];
}

export interface CurrencyExposure {
  currency: string;
  outstanding: number;
  openCount: number;
  byMarket: { market: Market; outstanding: number; openCount: number }[];
  byType: { type: ClaimType; outstanding: number; openCount: number }[];
}

/** RFC 7807 problem details. 422 adds a per-field `errors` map. */
export interface Problem {
  title: string;
  detail?: string;
  status: number;
  errors?: Record<string, string[]>;
}

export interface QueueQuery {
  status?: ClaimStatus;
  assigned?: 'me' | 'unassigned' | 'any';
  market?: Market;
  type?: ClaimType;
  page?: number;
  pageSize?: number;
}

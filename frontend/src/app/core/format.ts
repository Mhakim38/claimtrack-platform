import { ClaimStatus } from './api.models';

const STATUS_LABELS: Record<ClaimStatus, string> = {
  Submitted: 'Submitted',
  UnderReview: 'Under review',
  AwaitingInformation: 'Awaiting information',
  Approved: 'Approved',
  Settled: 'Settled',
  Rejected: 'Rejected',
};

const EVENT_LABELS: Record<string, string> = {
  ClaimSubmitted: 'Claim submitted',
  ClaimAssigned: 'Claim assigned',
  ReserveSet: 'Reserve updated',
  InformationRequested: 'Information requested',
  InformationProvided: 'Information provided',
  ClaimApproved: 'Claim approved',
  ClaimSettled: 'Claim settled',
  ClaimRejected: 'Claim rejected',
};

export function statusLabel(status: ClaimStatus): string {
  return STATUS_LABELS[status] ?? status;
}

/** Unknown event types fall back to the raw name rather than disappearing. */
export function eventLabel(type: string): string {
  return EVENT_LABELS[type] ?? type;
}

/**
 * Always shows the currency code and 2 decimals, e.g. "MYR 4,500.00" or "IDR 3,500.00".
 * Two decimals for every currency, like the API (Intl would drop them for IDR). Never add amounts across currencies.
 */
export function formatMoney(amount: number | null | undefined, currency: string): string {
  if (amount === null || amount === undefined) return '-';
  return new Intl.NumberFormat('en', {
    style: 'currency',
    currency,
    currencyDisplay: 'code',
    minimumFractionDigits: 2,
    maximumFractionDigits: 2,
  }).format(amount);
}

/** "1 Dec 2026". Date-only strings (yyyy-MM-dd) are read as calendar dates, not UTC midnight. */
export function formatDate(value: string | null | undefined): string {
  if (!value) return '-';
  const date = /^\d{4}-\d{2}-\d{2}$/.test(value) ? new Date(`${value}T00:00:00`) : new Date(value);
  return new Intl.DateTimeFormat('en-GB', { day: 'numeric', month: 'short', year: 'numeric' }).format(date);
}

/** "1 Dec 2026, 18:30" in the browser's time zone. */
export function formatDateTime(value: string | null | undefined): string {
  if (!value) return '-';
  const date = new Date(value);
  const day = formatDate(value);
  const time = new Intl.DateTimeFormat('en-GB', { hour: '2-digit', minute: '2-digit', hour12: false }).format(date);
  return `${day}, ${time}`;
}

/** "18:30:05", for the refresh stamp. */
export function formatTime(date: Date): string {
  return new Intl.DateTimeFormat('en-GB', { hour: '2-digit', minute: '2-digit', second: '2-digit', hour12: false }).format(date);
}

/** Today's local date as yyyy-MM-dd, for the date input's max. */
export function localToday(now: Date = new Date()): string {
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${now.getFullYear()}-${pad(now.getMonth() + 1)}-${pad(now.getDate())}`;
}

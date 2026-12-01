import { HttpClient, HttpHeaders, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import {
  ClaimDetail,
  ClaimListItem,
  CurrencyExposure,
  Notification,
  Paged,
  Policy,
  QueueQuery,
  SubmitClaimRequest,
  SubmitClaimResponse,
  User,
  Workload,
} from './api.models';

const BASE = '/api/v1';

/** Every API call in one place. Officer actions send If-Match with the version on screen. */
@Injectable({ providedIn: 'root' })
export class ApiService {
  private http = inject(HttpClient);

  users(): Observable<User[]> {
    return this.http.get<User[]>(`${BASE}/users`);
  }

  policies(): Observable<Policy[]> {
    return this.http.get<Policy[]>(`${BASE}/policies`);
  }

  claims(query: QueueQuery = {}): Observable<Paged<ClaimListItem>> {
    let params = new HttpParams();
    for (const [key, value] of Object.entries(query)) {
      if (value !== undefined && value !== null && value !== '') params = params.set(key, String(value));
    }
    return this.http.get<Paged<ClaimListItem>>(`${BASE}/claims`, { params });
  }

  claim(id: string): Observable<ClaimDetail> {
    return this.http.get<ClaimDetail>(`${BASE}/claims/${id}`);
  }

  submitClaim(body: SubmitClaimRequest): Observable<SubmitClaimResponse> {
    return this.http.post<SubmitClaimResponse>(`${BASE}/claims`, body);
  }

  answer(claimId: string, requestId: string, response: string): Observable<ClaimDetail> {
    return this.http.post<ClaimDetail>(
      `${BASE}/claims/${claimId}/information-requests/${requestId}/response`,
      { response },
    );
  }

  /** From the queue there is no version, so no If-Match; the API still rejects a second officer. */
  assign(id: string, version?: number): Observable<ClaimDetail> {
    return this.http.post<ClaimDetail>(`${BASE}/claims/${id}/assign`, null, { headers: ifMatch(version) });
  }

  setReserve(id: string, amount: number, version: number): Observable<ClaimDetail> {
    return this.http.put<ClaimDetail>(`${BASE}/claims/${id}/reserve`, { amount }, { headers: ifMatch(version) });
  }

  requestInformation(id: string, question: string, version: number): Observable<ClaimDetail> {
    return this.http.post<ClaimDetail>(`${BASE}/claims/${id}/information-requests`, { question }, { headers: ifMatch(version) });
  }

  approve(id: string, amount: number, version: number): Observable<ClaimDetail> {
    return this.http.post<ClaimDetail>(`${BASE}/claims/${id}/approve`, { amount }, { headers: ifMatch(version) });
  }

  settle(id: string, version: number): Observable<ClaimDetail> {
    return this.http.post<ClaimDetail>(`${BASE}/claims/${id}/settle`, null, { headers: ifMatch(version) });
  }

  reject(id: string, reason: string, version: number): Observable<ClaimDetail> {
    return this.http.post<ClaimDetail>(`${BASE}/claims/${id}/reject`, { reason }, { headers: ifMatch(version) });
  }

  notifications(): Observable<Notification[]> {
    return this.http.get<Notification[]>(`${BASE}/notifications`);
  }

  workload(): Observable<Workload> {
    return this.http.get<Workload>(`${BASE}/dashboard/workload`);
  }

  exposure(): Observable<CurrencyExposure[]> {
    return this.http.get<CurrencyExposure[]>(`${BASE}/dashboard/exposure`);
  }
}

function ifMatch(version?: number): HttpHeaders {
  return version === undefined ? new HttpHeaders() : new HttpHeaders({ 'If-Match': `"${version}"` });
}

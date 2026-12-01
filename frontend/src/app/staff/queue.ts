import { afterNextRender, Component, computed, DestroyRef, inject, Injector, OnInit, signal, viewChild } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { tap } from 'rxjs';
import { ApiService } from '../core/api.service';
import {
  CLAIM_STATUSES,
  CLAIM_TYPES,
  ClaimListItem,
  ClaimStatus,
  ClaimType,
  MARKETS,
  Market,
  Paged,
  Problem,
  QueueQuery,
} from '../core/api.models';
import { formatTime } from '../core/format';
import { POLL_MS, startPolling } from '../core/polling';
import { toProblem } from '../core/problem';
import { SessionService } from '../core/session.service';
import { Banner } from '../shared/banner';
import { Pager } from '../shared/pager';
import { DatePipe, MoneyPipe, StatusLabelPipe } from '../shared/pipes';
import { RefreshStamp } from '../shared/refresh-stamp';
import { State } from '../shared/state';
import { StatusBadge } from '../shared/status-badge';

type Tab = 'unassigned' | 'mine' | 'all';

/**
 * Staff work queue. Tab, filters and page live in the query string so Back works.
 * Unassigned = Submitted and nobody's; Mine = assigned to me; All = everything.
 */
@Component({
  selector: 'ct-queue',
  imports: [RouterLink, StatusBadge, MoneyPipe, DatePipe, StatusLabelPipe, State, Pager, RefreshStamp, Banner],
  templateUrl: './queue.html',
  styleUrl: './queue.css',
})
export class Queue implements OnInit {
  private api = inject(ApiService);
  /** For focus moves that must wait until the change is on screen. */
  private injector = inject(Injector);
  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private destroyRef = inject(DestroyRef);
  protected session = inject(SessionService);

  protected readonly statuses = CLAIM_STATUSES;
  protected readonly markets = MARKETS;
  protected readonly types = CLAIM_TYPES;

  /** Managers are view-only: no Mine tab, no Assign to me. */
  protected readonly isOfficer = computed(() => this.session.role() === 'Officer');
  protected readonly tabs = computed(() => {
    const all: { id: Tab; label: string }[] = [
      { id: 'unassigned', label: 'Unassigned' },
      { id: 'mine', label: 'Mine' },
      { id: 'all', label: 'All' },
    ];
    return this.isOfficer() ? all : all.filter((t) => t.id !== 'mine');
  });

  protected readonly tab = signal<Tab>('unassigned');
  protected readonly status = signal<ClaimStatus | ''>('');
  protected readonly market = signal<Market | ''>('');
  protected readonly type = signal<ClaimType | ''>('');
  protected readonly page = signal(1);

  protected readonly data = signal<Paged<ClaimListItem> | null>(null);
  protected readonly loading = signal(true);
  protected readonly loadError = signal<Problem | null>(null);
  protected readonly pollFailed = signal(false);
  protected readonly updatedAt = signal<Date | null>(null);
  protected readonly assigningId = signal<string | null>(null);
  protected readonly actionError = signal<Problem | null>(null);
  private actionBanner = viewChild<Banner>('actionBanner');
  protected poll!: { next(): void };

  protected readonly filtersOn = computed(() => !!(this.market() || this.type() || (this.tab() !== 'unassigned' && this.status())));

  ngOnInit(): void {
    // Read state from the URL on every navigation (including Back), then fetch.
    this.route.queryParamMap.subscribe((q) => {
      const tab = (q.get('tab') as Tab) || 'unassigned';
      this.tab.set(this.tabs().some((t) => t.id === tab) ? tab : 'unassigned');
      this.status.set((q.get('status') as ClaimStatus) || '');
      this.market.set((q.get('market') as Market) || '');
      this.type.set((q.get('type') as ClaimType) || '');
      this.page.set(Number(q.get('page')) || 1);
      if (this.poll) this.fetch().subscribe({ error: () => {} });
    });
    this.poll = startPolling(POLL_MS.queue, () => this.fetch(), this.destroyRef);
  }

  protected query(): QueueQuery {
    const q: QueueQuery = { page: this.page() };
    if (this.tab() === 'unassigned') {
      q.status = 'Submitted';
      q.assigned = 'unassigned';
    } else {
      q.assigned = this.tab() === 'mine' ? 'me' : 'any';
      if (this.status()) q.status = this.status() as ClaimStatus;
    }
    if (this.market()) q.market = this.market() as Market;
    if (this.type()) q.type = this.type() as ClaimType;
    return q;
  }

  private fetch() {
    const query = this.query();
    const key = JSON.stringify(query);
    return this.api.claims(query).pipe(
      tap({
        next: (data) => {
          // The filters changed while this was in flight: drop it, the newer request will land.
          if (key !== JSON.stringify(this.query())) return;
          this.data.set(data);
          this.loading.set(false);
          this.loadError.set(null);
          this.pollFailed.set(false);
          this.updatedAt.set(new Date());
        },
        error: (err) => {
          if (this.data()) this.pollFailed.set(true);
          else this.loadError.set(toProblem(err));
          this.loading.set(false);
        },
      }),
    );
  }

  /** Any change to tab or filters goes back to page 1. */
  protected setParams(changes: Record<string, string | number | null>, resetPage = true): void {
    const params = { tab: this.tab(), status: this.status() || null, market: this.market() || null, type: this.type() || null, page: this.page() as number | null, ...changes };
    if (resetPage && !('page' in changes)) params.page = null;
    if (params.page === 1) params.page = null;
    if (params.tab === 'unassigned') params.status = null;
    this.router.navigate([], { queryParams: params });
  }

  protected selectTab(tab: Tab): void {
    this.setParams({ tab });
  }

  protected clearFilters(): void {
    this.setParams({ status: null, market: null, type: null });
  }

  protected emptyText(): string {
    if (this.filtersOn()) return 'No claims match these filters.';
    switch (this.tab()) {
      case 'unassigned':
        return 'No unassigned claims.';
      case 'mine':
        return 'No claims assigned to you.';
      default:
        return 'No claims.';
    }
  }

  protected lastGoodTime(): string {
    const d = this.updatedAt();
    return d ? formatTime(d) : '';
  }

  /** From the list there is no version, so no If-Match; a second officer gets 409 from the API. */
  assign(c: ClaimListItem): void {
    if (this.assigningId() !== null) return; // one assign at a time
    this.assigningId.set(c.id);
    this.actionError.set(null);
    this.api.assign(c.id).subscribe({
      next: () => this.router.navigate(['/staff/claims', c.id], { state: { flash: `${c.claimNumber} assigned to you.` } }),
      error: (err) => {
        this.assigningId.set(null);
        this.actionError.set(toProblem(err));
        this.poll.next();
        afterNextRender(() => this.actionBanner()?.focus(), { injector: this.injector });
      },
    });
  }

  protected isServerProblem(p: Problem): boolean {
    return p.status === 0 || p.status >= 500;
  }
}

import { DestroyRef, effect, signal, untracked } from '@angular/core';
import { Observable, Subject, tap } from 'rxjs';
import { ApiService } from './api.service';
import { ClaimDetail, Problem } from './api.models';
import { POLL_MS, startPolling } from './polling';
import { toProblem } from './problem';

/**
 * Loading and polling for one claim, shared by the claimant detail and the officer assessment.
 * - Polls every 10s while visible, and not while `paused()` (the user is editing); fetches at once when editing ends.
 * - Ignores any response older than the claim on screen (a slow poll must not bring back old data).
 * - A failed poll keeps the old data and records when it last worked.
 */
export class ClaimPage {
  readonly claim = signal<ClaimDetail | null>(null);
  readonly loading = signal(true);
  readonly notFound = signal(false);
  readonly loadError = signal<Problem | null>(null);
  readonly updatedAt = signal<Date | null>(null);
  readonly pollFailed = signal(false);
  private poll = new Subject<void>();

  /** `id` is read lazily because route inputs are only set by ngOnInit. */
  constructor(
    private api: ApiService,
    private id: () => string,
    private destroyRef: DestroyRef,
    private paused: () => boolean,
    private onChange: (previous: ClaimDetail | null, next: ClaimDetail) => void = () => {},
  ) {
    // When editing ends (paused goes true → false), fetch at once instead of waiting for the next tick.
    // Created in a component field initializer, so effect() has its injection context.
    let wasPaused = false;
    effect(() => {
      const isPaused = this.paused();
      if (wasPaused && !isPaused) untracked(() => this.refresh());
      wasPaused = isPaused;
    });
  }

  /** Call from ngOnInit: the first load runs at once, then the 10s polling. */
  start(): void {
    this.poll = startPolling(POLL_MS.claim, () => this.fetch(), this.destroyRef, this.paused);
  }

  /** Refresh button and Retry. */
  refresh(): void {
    this.poll.next();
  }

  /** Fetch now, even while editing (used after a 409 or a failed action). */
  reload(): Observable<ClaimDetail> {
    return this.fetch();
  }

  /** Take a claim from the server, unless it is older than the one on screen. */
  accept(next: ClaimDetail): void {
    const previous = this.claim();
    if (previous && next.version < previous.version) return;
    this.claim.set(next);
    this.updatedAt.set(new Date());
    this.pollFailed.set(false);
    this.onChange(previous, next);
  }

  private fetch(): Observable<ClaimDetail> {
    return this.api.claim(this.id()).pipe(
      tap({
        next: (c) => {
          this.accept(c);
          this.loading.set(false);
          this.loadError.set(null);
        },
        error: (err) => {
          const problem = toProblem(err);
          if (problem.status === 404) this.notFound.set(true);
          else if (!this.claim()) this.loadError.set(problem);
          else this.pollFailed.set(true);
          this.loading.set(false);
        },
      }),
    );
  }
}

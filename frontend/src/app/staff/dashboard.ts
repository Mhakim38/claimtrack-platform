import { Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { Observable, catchError, forkJoin, map, of, tap } from 'rxjs';
import { ApiService } from '../core/api.service';
import { CurrencyExposure, Problem, Workload } from '../core/api.models';
import { formatTime } from '../core/format';
import { POLL_MS, startPolling } from '../core/polling';
import { toProblem } from '../core/problem';
import { MoneyPipe } from '../shared/pipes';
import { Banner } from '../shared/banner';
import { RefreshStamp } from '../shared/refresh-stamp';
import { State } from '../shared/state';

/** One independently loaded section: its data, first-load state and error. */
class Section<T> {
  readonly data = signal<T | null>(null);
  readonly loading = signal(true);
  readonly error = signal<Problem | null>(null);
  /** The last poll failed while older data is on screen. */
  readonly pollFailed = signal(false);

  constructor(private load: () => Observable<T>) {}

  /** Emits true on success, false on failure (never errors, so one section can't break the other). */
  fetch(): Observable<boolean> {
    return this.load().pipe(
      tap((d) => {
        this.data.set(d);
        this.error.set(null);
        this.pollFailed.set(false);
        this.loading.set(false);
      }),
      map(() => true),
      // A failed poll keeps the old numbers and says so; only a failed first load shows the error.
      catchError((err) => {
        if (this.data()) this.pollFailed.set(true);
        else this.error.set(toProblem(err));
        this.loading.set(false);
        return of(false);
      }),
    );
  }
}

/**
 * Team workload and performance, plus outstanding liability per currency.
 * No conversion between currencies and no grand total (no FX in scope).
 */
@Component({
  selector: 'ct-dashboard',
  imports: [MoneyPipe, RefreshStamp, State, Banner],
  templateUrl: './dashboard.html',
  styleUrl: './dashboard.css',
})
export class Dashboard implements OnInit {
  private api = inject(ApiService);
  private destroyRef = inject(DestroyRef);

  protected readonly workload = new Section<Workload>(() => this.api.workload());
  protected readonly exposure = new Section<CurrencyExposure[]>(() => this.api.exposure());
  protected readonly updatedAt = signal<Date | null>(null);
  protected poll!: { next(): void };

  ngOnInit(): void {
    this.poll = startPolling(
      POLL_MS.dashboard,
      // "Updated" only moves when both sections refreshed.
      () =>
        forkJoin([this.workload.fetch(), this.exposure.fetch()]).pipe(
          tap(([w, e]) => {
            if (w && e) this.updatedAt.set(new Date());
          }),
        ),
      this.destroyRef,
    );
  }

  protected lastGoodTime(): string {
    const d = this.updatedAt();
    return d ? formatTime(d) : '';
  }

  protected days(n: number | null): string {
    if (n === null || n === undefined) return '-';
    return n === 1 ? '1 day' : `${n} days`;
  }
}

import { DestroyRef } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { EMPTY, Observable, Subject, catchError, exhaustMap, filter, fromEvent, interval, merge, startWith } from 'rxjs';

/** Polling intervals (ADR-002: polling instead of push). */
export const POLL_MS = {
  claim: 10_000,
  queue: 10_000,
  notifications: 10_000,
  dashboard: 30_000,
};

/**
 * Runs `load` now, then every `ms` while the tab is visible and `paused()` is false.
 * Returns to a visible tab → loads at once. `exhaustMap` means requests never overlap.
 * Call `refresh.next()` to load on demand (Refresh button, end of editing).
 * Stops when the component is destroyed. `load` handles its own errors.
 */
export function startPolling(
  ms: number,
  load: () => Observable<unknown>,
  destroyRef: DestroyRef,
  paused: () => boolean = () => false,
): Subject<void> {
  const refresh = new Subject<void>();
  merge(interval(ms), fromEvent(document, 'visibilitychange'), refresh)
    .pipe(
      startWith(null),
      filter(() => document.visibilityState === 'visible' && !paused()),
      exhaustMap(() => load().pipe(catchError(() => EMPTY))),
      takeUntilDestroyed(destroyRef),
    )
    .subscribe();
  return refresh;
}
